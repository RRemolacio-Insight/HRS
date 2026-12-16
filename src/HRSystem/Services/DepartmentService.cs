using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Services;

public sealed record DepartmentSummary(
    Department Department,
    int Headcount,
    int OnLeaveToday,
    double AverageTenureYears,
    int OpenRoles,
    IReadOnlyList<Employee> Preview);

public class DepartmentService(IDbContextFactory<HrDbContext> dbFactory, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    public async Task<List<Department>> ListAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);
    }

    public async Task<List<DepartmentSummary>> SummariesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = Today;

        var departments = await db.Departments.AsNoTracking()
            .Include(d => d.Lead)
            .OrderBy(d => d.Name)
            .ToListAsync(ct);
        var people = await db.Employees.AsNoTracking()
            .Where(e => e.Status != EmploymentStatus.Terminated)
            .ToListAsync(ct);
        var away = await db.LeaveRequests.AsNoTracking()
            .Where(l => l.Status == LeaveStatus.Approved && l.StartDate <= today && l.EndDate >= today)
            .Select(l => l.EmployeeId)
            .ToListAsync(ct);
        var openRoles = await db.JobOpenings.AsNoTracking()
            .Where(j => j.Status == OpeningStatus.Open && j.DepartmentId != null)
            .GroupBy(j => j.DepartmentId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return departments.Select(d =>
        {
            var members = people.Where(p => p.DepartmentId == d.Id).ToList();
            var tenure = members.Count == 0 ? 0 : members.Average(m => (today.DayNumber - m.HireDate.DayNumber) / 365.25);
            return new DepartmentSummary(
                d,
                members.Count,
                members.Count(m => away.Contains(m.Id)),
                tenure,
                openRoles.GetValueOrDefault(d.Id),
                members.OrderBy(m => m.Id == d.LeadId ? 0 : 1).ThenBy(m => m.HireDate).Take(5).ToList());
        }).ToList();
    }

    public async Task<OperationResult<int>> SaveAsync(Department input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var code = input.Code.Trim().ToUpperInvariant();
        var name = input.Name.Trim();

        if (await db.Departments.AnyAsync(d => d.Code == code && d.Id != input.Id, ct))
            return OperationResult<int>.Fail($"The code {code} is already taken.");
        if (await db.Departments.AnyAsync(d => d.Name == name && d.Id != input.Id, ct))
            return OperationResult<int>.Fail($"There's already a department called {name}.");

        var entity = input.Id == 0
            ? db.Departments.Add(new Department()).Entity
            : await db.Departments.FirstOrDefaultAsync(d => d.Id == input.Id, ct)
              ?? throw new InvalidOperationException("Department not found.");

        entity.Name = name;
        entity.Code = code;
        entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        entity.LeadId = input.LeadId;
        await db.SaveChangesAsync(ct);
        return OperationResult<int>.Ok(entity.Id);
    }

    public async Task<OperationResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var dept = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (dept is null) return OperationResult.Fail("Department not found.");

        var members = await db.Employees.CountAsync(e => e.DepartmentId == id && e.Status != EmploymentStatus.Terminated, ct);
        if (members > 0)
            return OperationResult.Fail($"Move the {members} {(members == 1 ? "person" : "people")} in {dept.Name} somewhere else first.");

        db.Departments.Remove(dept);
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }
}
