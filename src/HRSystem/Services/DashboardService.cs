using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Services;

public sealed record Anniversary(Employee Person, DateOnly Date, int Years);

public sealed record DepartmentCount(int Id, string Name, int Count);

public sealed record OverviewData(
    int Headcount,
    int HeadcountYearAgo,
    int JoinedLast90Days,
    int LeftLast90Days,
    int OpenRoles,
    int ActiveCandidates,
    IReadOnlyList<LeaveRequest> OutToday,
    IReadOnlyList<LeaveRequest> Pending,
    IReadOnlyList<DepartmentCount> ByDepartment,
    IReadOnlyList<Employee> RecentHires,
    IReadOnlyList<Anniversary> Anniversaries);

public class DashboardService(IDbContextFactory<HrDbContext> dbFactory, TimeProvider clock)
{
    public async Task<OverviewData> GetAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var people = await db.Employees.AsNoTracking().Include(e => e.Department).ToListAsync(ct);
        var current = people.Where(p => p.Status != EmploymentStatus.Terminated).ToList();

        var yearAgo = today.AddYears(-1);
        var headcountYearAgo = people.Count(p => p.HireDate <= yearAgo && (p.TerminationDate is null || p.TerminationDate > yearAgo));

        var cutoff = today.AddDays(-90);
        var leaveToday = await db.LeaveRequests.AsNoTracking()
            .Include(l => l.Employee).ThenInclude(e => e!.Department)
            .Where(l => l.Status == LeaveStatus.Approved && l.StartDate <= today && l.EndDate >= today)
            .OrderBy(l => l.EndDate)
            .ToListAsync(ct);
        var pending = await db.LeaveRequests.AsNoTracking()
            .Include(l => l.Employee)
            .Where(l => l.Status == LeaveStatus.Pending)
            .OrderBy(l => l.StartDate)
            .ToListAsync(ct);

        var openRoles = await db.JobOpenings.CountAsync(j => j.Status == OpeningStatus.Open, ct);
        var activeCandidates = await db.Candidates.CountAsync(c =>
            c.JobOpening!.Status == OpeningStatus.Open &&
            c.Stage != CandidateStage.Hired && c.Stage != CandidateStage.Rejected, ct);

        var byDept = current
            .Where(p => p.Department is not null)
            .GroupBy(p => (p.Department!.Id, p.Department.Name))
            .Select(g => new DepartmentCount(g.Key.Id, g.Key.Name, g.Count()))
            .OrderByDescending(d => d.Count)
            .ToList();

        var anniversaries = current
            .Select(p =>
            {
                var next = NextOccurrence(p.HireDate, today);
                return new Anniversary(p, next, next.Year - p.HireDate.Year);
            })
            .Where(a => a.Years >= 1 && a.Date <= today.AddDays(30))
            .OrderBy(a => a.Date)
            .Take(6)
            .ToList();

        return new OverviewData(
            current.Count,
            headcountYearAgo,
            current.Count(p => p.HireDate >= cutoff),
            people.Count(p => p.TerminationDate >= cutoff),
            openRoles,
            activeCandidates,
            leaveToday,
            pending,
            byDept,
            current.OrderByDescending(p => p.HireDate).Take(5).ToList(),
            anniversaries);
    }

    private static DateOnly NextOccurrence(DateOnly date, DateOnly today)
    {
        var day = Math.Min(date.Day, DateTime.DaysInMonth(today.Year, date.Month));
        var candidate = new DateOnly(today.Year, date.Month, day);
        if (candidate < today)
        {
            day = Math.Min(date.Day, DateTime.DaysInMonth(today.Year + 1, date.Month));
            candidate = new DateOnly(today.Year + 1, date.Month, day);
        }
        return candidate;
    }
}
