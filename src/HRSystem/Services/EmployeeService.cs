using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Services;

public enum PeopleSort { Name, Department, HireDate, Title }

public sealed record PeopleQuery(
    string? Search = null,
    int? DepartmentId = null,
    EmploymentStatus? Status = null,
    bool IncludeFormer = false,
    PeopleSort Sort = PeopleSort.Name,
    bool Descending = false);

public sealed record PersonOption(int Id, string Name, string Title);

public class EmployeeService(IDbContextFactory<HrDbContext> dbFactory)
{
    public async Task<List<Employee>> ListAsync(PeopleQuery query, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.Employees.AsNoTracking().Include(e => e.Department).Include(e => e.Manager).AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = $"%{query.Search.Trim()}%";
            q = q.Where(e =>
                EF.Functions.Like(e.FirstName + " " + e.LastName, term) ||
                EF.Functions.Like(e.Email, term) ||
                EF.Functions.Like(e.JobTitle, term) ||
                EF.Functions.Like(e.EmployeeNumber, term));
        }

        if (query.DepartmentId is { } deptId) q = q.Where(e => e.DepartmentId == deptId);
        if (query.Status is { } status) q = q.Where(e => e.Status == status);
        else if (!query.IncludeFormer) q = q.Where(e => e.Status != EmploymentStatus.Terminated);

        q = (query.Sort, query.Descending) switch
        {
            (PeopleSort.Department, false) => q.OrderBy(e => e.Department!.Name).ThenBy(e => e.FirstName),
            (PeopleSort.Department, true) => q.OrderByDescending(e => e.Department!.Name).ThenBy(e => e.FirstName),
            (PeopleSort.HireDate, false) => q.OrderBy(e => e.HireDate),
            (PeopleSort.HireDate, true) => q.OrderByDescending(e => e.HireDate),
            (PeopleSort.Title, false) => q.OrderBy(e => e.JobTitle),
            (PeopleSort.Title, true) => q.OrderByDescending(e => e.JobTitle),
            (_, true) => q.OrderByDescending(e => e.FirstName).ThenByDescending(e => e.LastName),
            _ => q.OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
        };

        return await q.ToListAsync(ct);
    }

    public async Task<Employee?> GetProfileAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Employees.AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Manager)
            .Include(e => e.DirectReports.Where(r => r.Status != EmploymentStatus.Terminated))
            .Include(e => e.LeaveRequests.OrderByDescending(l => l.StartDate))
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<Employee?> GetForEditAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<List<PersonOption>> ManagerOptionsAsync(int? excludeId = null, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Employees.AsNoTracking()
            .Where(e => e.Status != EmploymentStatus.Terminated && e.Id != excludeId)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Select(e => new PersonOption(e.Id, e.FirstName + " " + e.LastName, e.JobTitle))
            .ToListAsync(ct);
    }

    public async Task<OperationResult<int>> SaveAsync(Employee input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var email = input.Email.Trim().ToLowerInvariant();

        if (await db.Employees.AnyAsync(e => e.Email == email && e.Id != input.Id, ct))
            return OperationResult<int>.Fail("Someone already uses that email address.");

        if (input.ManagerId is { } managerId && input.Id != 0)
        {
            if (managerId == input.Id)
                return OperationResult<int>.Fail("A person can't report to themselves.");

            // Walk up the chain to make sure we don't create a reporting loop.
            var managers = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.ManagerId, ct);
            int? cursor = managerId;
            var guard = 0;
            while (cursor is { } current && guard++ < 500)
            {
                if (current == input.Id)
                    return OperationResult<int>.Fail("That manager reports to this person, which would create a loop.");
                cursor = managers.GetValueOrDefault(current);
            }
        }

        Employee entity;
        if (input.Id == 0)
        {
            var lastNumber = await db.Employees
                .Select(e => e.EmployeeNumber)
                .ToListAsync(ct);
            var next = lastNumber
                .Select(n => int.TryParse(n.AsSpan(2), out var v) ? v : 0)
                .DefaultIfEmpty(1000)
                .Max() + 1;
            entity = new Employee { EmployeeNumber = $"E-{next}" };
            db.Employees.Add(entity);
        }
        else
        {
            entity = await db.Employees.FirstOrDefaultAsync(e => e.Id == input.Id, ct)
                ?? throw new InvalidOperationException("Employee not found.");
        }

        entity.FirstName = input.FirstName.Trim();
        entity.LastName = input.LastName.Trim();
        entity.Email = email;
        entity.Phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        entity.JobTitle = input.JobTitle.Trim();
        entity.Location = string.IsNullOrWhiteSpace(input.Location) ? null : input.Location.Trim();
        entity.DepartmentId = input.DepartmentId;
        entity.ManagerId = input.ManagerId;
        entity.HireDate = input.HireDate;
        entity.EmploymentType = input.EmploymentType;
        entity.AnnualSalary = input.AnnualSalary;
        // Offboarding goes through OffboardAsync; the form only toggles Active / On leave.
        if (entity.Status != EmploymentStatus.Terminated && input.Status != EmploymentStatus.Terminated)
            entity.Status = input.Status;

        await db.SaveChangesAsync(ct);
        return OperationResult<int>.Ok(entity.Id);
    }

    public async Task<OperationResult> OffboardAsync(int id, DateOnly lastDay, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var person = await db.Employees.Include(e => e.DirectReports).FirstOrDefaultAsync(e => e.Id == id, ct);
        if (person is null) return OperationResult.Fail("Employee not found.");
        if (person.Status == EmploymentStatus.Terminated) return OperationResult.Fail("This person has already left.");
        if (lastDay < person.HireDate) return OperationResult.Fail("Last day can't be before the hire date.");

        person.Status = EmploymentStatus.Terminated;
        person.TerminationDate = lastDay;

        // Reports move up to the departing person's manager.
        foreach (var report in person.DirectReports) report.ManagerId = person.ManagerId;

        var pending = await db.LeaveRequests
            .Where(l => l.EmployeeId == id && l.Status == LeaveStatus.Pending)
            .ToListAsync(ct);
        foreach (var l in pending) l.Status = LeaveStatus.Cancelled;

        await db.Departments.Where(d => d.LeadId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.LeadId, (int?)null), ct);

        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    public async Task<OperationResult> ReinstateAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var person = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (person is null) return OperationResult.Fail("Employee not found.");
        person.Status = EmploymentStatus.Active;
        person.TerminationDate = null;
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }
}
