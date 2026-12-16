using System.ComponentModel.DataAnnotations;
using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Services;

public enum LeaveView { Pending, Upcoming, History }

public sealed record LeaveBalance(LeaveType Type, int? Allowance, int Used, int Pending)
{
    public int? Remaining => Allowance is { } a ? a - Used - Pending : null;
}

public class LeaveDraft
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose who the request is for.")]
    public int EmployeeId { get; set; }

    public LeaveType Type { get; set; } = LeaveType.Vacation;

    [Required(ErrorMessage = "Pick a start date.")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "Pick an end date.")]
    public DateOnly? EndDate { get; set; }

    [StringLength(280)]
    public string? Note { get; set; }
}

public class LeaveService(IDbContextFactory<HrDbContext> dbFactory, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
    private DateTime Now => clock.GetLocalNow().DateTime;

    public async Task<List<LeaveRequest>> ListAsync(LeaveView view, int? departmentId = null, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = Today;
        var q = db.LeaveRequests.AsNoTracking()
            .Include(l => l.Employee).ThenInclude(e => e!.Department)
            .AsQueryable();

        if (departmentId is { } d) q = q.Where(l => l.Employee!.DepartmentId == d);

        q = view switch
        {
            LeaveView.Pending => q.Where(l => l.Status == LeaveStatus.Pending).OrderBy(l => l.StartDate),
            LeaveView.Upcoming => q.Where(l => l.Status == LeaveStatus.Approved && l.EndDate >= today).OrderBy(l => l.StartDate),
            _ => q.Where(l => l.Status != LeaveStatus.Pending && (l.EndDate < today || l.Status != LeaveStatus.Approved))
                  .OrderByDescending(l => l.StartDate)
        };
        return await q.ToListAsync(ct);
    }

    /// <summary>Approved leave that overlaps the given window, for the team calendar.</summary>
    public async Task<List<LeaveRequest>> AbsencesAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.LeaveRequests.AsNoTracking()
            .Include(l => l.Employee)
            .Where(l => l.Status == LeaveStatus.Approved && l.StartDate <= to && l.EndDate >= from)
            .OrderBy(l => l.StartDate)
            .ToListAsync(ct);
    }

    public async Task<List<LeaveBalance>> BalancesAsync(int employeeId, int year, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var requests = await RequestsInYear(db, employeeId, year).ToListAsync(ct);

        return Enum.GetValues<LeaveType>()
            .Select(t => new LeaveBalance(
                t,
                LeaveCalendar.AnnualAllowance(t),
                requests.Where(r => r.Type == t && r.Status == LeaveStatus.Approved).Sum(r => r.Days),
                requests.Where(r => r.Type == t && r.Status == LeaveStatus.Pending).Sum(r => r.Days)))
            .ToList();
    }

    public async Task<OperationResult<int>> SubmitAsync(LeaveDraft draft, CancellationToken ct = default)
    {
        if (draft.StartDate is not { } start || draft.EndDate is not { } end)
            return OperationResult<int>.Fail("Pick both a start and an end date.");
        if (end < start)
            return OperationResult<int>.Fail("The end date is before the start date.");
        if (start < Today.AddDays(-30))
            return OperationResult<int>.Fail("Requests can only be backdated by up to 30 days.");

        var days = LeaveCalendar.WorkingDays(start, end);
        if (days == 0)
            return OperationResult<int>.Fail("That range only covers a weekend, so there's nothing to book.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var person = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == draft.EmployeeId, ct);
        if (person is null) return OperationResult<int>.Fail("Choose who the request is for.");
        if (person.Status == EmploymentStatus.Terminated)
            return OperationResult<int>.Fail($"{person.FullName} has left the company.");

        var clash = await db.LeaveRequests.AsNoTracking()
            .Where(l => l.EmployeeId == person.Id
                        && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved)
                        && l.StartDate <= end && l.EndDate >= start)
            .FirstOrDefaultAsync(ct);
        if (clash is not null)
            return OperationResult<int>.Fail(
                $"This overlaps an existing {clash.Status.ToString().ToLowerInvariant()} request ({clash.StartDate:d MMM} – {clash.EndDate:d MMM}).");

        if (LeaveCalendar.AnnualAllowance(draft.Type) is { } allowance)
        {
            var booked = await RequestsInYear(db, person.Id, start.Year)
                .Where(r => r.Type == draft.Type && (r.Status == LeaveStatus.Approved || r.Status == LeaveStatus.Pending))
                .SumAsync(r => r.Days, ct);
            var remaining = allowance - booked;
            if (days > remaining)
                return OperationResult<int>.Fail(
                    $"{person.FirstName} has {remaining} {draft.Type.ToString().ToLowerInvariant()} day{(remaining == 1 ? "" : "s")} left in {start.Year}, but this request needs {days}.");
        }

        var request = new LeaveRequest
        {
            EmployeeId = person.Id,
            Type = draft.Type,
            StartDate = start,
            EndDate = end,
            Days = days,
            Note = string.IsNullOrWhiteSpace(draft.Note) ? null : draft.Note.Trim(),
            Status = LeaveStatus.Pending,
            RequestedAt = Now
        };
        db.LeaveRequests.Add(request);
        await db.SaveChangesAsync(ct);
        return OperationResult<int>.Ok(request.Id);
    }

    public Task<OperationResult> ApproveAsync(int id, CancellationToken ct = default) =>
        DecideAsync(id, LeaveStatus.Approved, ct);

    public Task<OperationResult> DeclineAsync(int id, CancellationToken ct = default) =>
        DecideAsync(id, LeaveStatus.Declined, ct);

    public async Task<OperationResult> CancelAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var request = await db.LeaveRequests.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (request is null) return OperationResult.Fail("Request not found.");

        var cancellable = request.Status == LeaveStatus.Pending
                          || (request.Status == LeaveStatus.Approved && request.StartDate > Today);
        if (!cancellable) return OperationResult.Fail("Only pending or future approved requests can be cancelled.");

        request.Status = LeaveStatus.Cancelled;
        request.DecidedAt = Now;
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    private async Task<OperationResult> DecideAsync(int id, LeaveStatus outcome, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var request = await db.LeaveRequests.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (request is null) return OperationResult.Fail("Request not found.");
        if (request.Status != LeaveStatus.Pending)
            return OperationResult.Fail($"This request was already {request.Status.ToString().ToLowerInvariant()}.");

        request.Status = outcome;
        request.DecidedAt = Now;
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    private static IQueryable<LeaveRequest> RequestsInYear(HrDbContext db, int employeeId, int year)
    {
        var from = new DateOnly(year, 1, 1);
        var to = new DateOnly(year, 12, 31);
        return db.LeaveRequests.AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.StartDate >= from && r.StartDate <= to);
    }
}
