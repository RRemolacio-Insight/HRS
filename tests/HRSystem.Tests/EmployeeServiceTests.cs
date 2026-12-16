using HRSystem.Domain;
using HRSystem.Services;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Tests;

public class EmployeeServiceTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly EmployeeService _people;

    public EmployeeServiceTests() => _people = new EmployeeService(_db);

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Save_rejects_a_reporting_loop()
    {
        var boss = _db.AddPerson("Boss");
        var mid = _db.AddPerson("Mid", boss.Id);
        var ic = _db.AddPerson("Ic", mid.Id);

        var edit = await _people.GetForEditAsync(boss.Id);
        edit!.ManagerId = ic.Id;
        var result = await _people.SaveAsync(edit);

        Assert.False(result.Succeeded);
        Assert.Contains("loop", result.Error);
    }

    [Fact]
    public async Task Save_rejects_duplicate_email_case_insensitively()
    {
        _db.AddPerson("Ana");
        var dup = new Employee { FirstName = "Other", LastName = "Person", Email = "ANA@test.dev", JobTitle = "PM" };

        var result = await _people.SaveAsync(dup);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Offboarding_moves_reports_up_and_cancels_pending_leave()
    {
        var boss = _db.AddPerson("Boss");
        var mid = _db.AddPerson("Mid", boss.Id);
        var ic = _db.AddPerson("Ic", mid.Id);
        await using (var db = _db.CreateDbContext())
        {
            db.LeaveRequests.Add(new LeaveRequest
            {
                EmployeeId = mid.Id, Type = LeaveType.Vacation, Days = 1, Status = LeaveStatus.Pending,
                StartDate = new DateOnly(2027, 1, 4), EndDate = new DateOnly(2027, 1, 4)
            });
            await db.SaveChangesAsync();
        }

        var result = await _people.OffboardAsync(mid.Id, new DateOnly(2026, 12, 31));

        Assert.True(result.Succeeded, result.Error);
        await using var check = _db.CreateDbContext();
        Assert.Equal(boss.Id, (await check.Employees.FindAsync(ic.Id))!.ManagerId);
        Assert.Equal(EmploymentStatus.Terminated, (await check.Employees.FindAsync(mid.Id))!.Status);
        Assert.Equal(LeaveStatus.Cancelled, (await check.LeaveRequests.SingleAsync()).Status);
    }
}
