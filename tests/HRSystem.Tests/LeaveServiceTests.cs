using HRSystem.Domain;
using HRSystem.Services;

namespace HRSystem.Tests;

public class LeaveServiceTests : IDisposable
{
    // Wednesday 2026-12-16
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly TestDb _db = new();
    private readonly LeaveService _leave;

    public LeaveServiceTests() => _leave = new LeaveService(_db, new FixedClock(Today.ToDateTime(new TimeOnly(9, 0))));

    public void Dispose() => _db.Dispose();

    private LeaveDraft Draft(int employeeId, DateOnly start, DateOnly end, LeaveType type = LeaveType.Vacation) =>
        new() { EmployeeId = employeeId, Type = type, StartDate = start, EndDate = end };

    [Fact]
    public void WorkingDays_skips_weekends()
    {
        // Fri 18 Dec → Mon 21 Dec
        Assert.Equal(2, LeaveCalendar.WorkingDays(new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 21)));
        Assert.Equal(0, LeaveCalendar.WorkingDays(new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public async Task Submit_records_working_days_as_pending()
    {
        var p = _db.AddPerson("Ana");
        var result = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 22)));

        Assert.True(result.Succeeded, result.Error);
        var pending = await _leave.ListAsync(LeaveView.Pending);
        var request = Assert.Single(pending);
        Assert.Equal(3, request.Days);
    }

    [Fact]
    public async Task Submit_rejects_weekend_only_range()
    {
        var p = _db.AddPerson("Ana");
        var result = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 20)));

        Assert.False(result.Succeeded);
        Assert.Contains("weekend", result.Error);
    }

    [Fact]
    public async Task Submit_rejects_overlap_with_existing_request()
    {
        var p = _db.AddPerson("Ana");
        var first = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23)));
        await _leave.ApproveAsync(first.Value);

        var clash = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)));

        Assert.False(clash.Succeeded);
        Assert.Contains("overlaps", clash.Error);
    }

    [Fact]
    public async Task Declined_requests_do_not_block_new_ones()
    {
        var p = _db.AddPerson("Ana");
        var first = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23)));
        await _leave.DeclineAsync(first.Value);

        var again = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23)));

        Assert.True(again.Succeeded, again.Error);
    }

    [Fact]
    public async Task Submit_counts_pending_days_against_the_allowance()
    {
        var p = _db.AddPerson("Ana");
        // 15 working days in January, then 5 more in February = 20, the full allowance.
        Assert.True((await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 22)))).Succeeded);
        Assert.True((await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 5)))).Succeeded);

        var over = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1)));

        Assert.False(over.Succeeded);
        Assert.Contains("0 vacation days left", over.Error);

        var unpaid = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), LeaveType.Unpaid));
        Assert.True(unpaid.Succeeded, unpaid.Error);
    }

    [Fact]
    public async Task A_request_can_only_be_decided_once()
    {
        var p = _db.AddPerson("Ana");
        var r = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 21)));

        Assert.True((await _leave.ApproveAsync(r.Value)).Succeeded);
        var second = await _leave.DeclineAsync(r.Value);

        Assert.False(second.Succeeded);
    }

    [Fact]
    public async Task Approved_leave_already_started_cannot_be_cancelled()
    {
        var p = _db.AddPerson("Ana");
        var r = await _leave.SubmitAsync(Draft(p.Id, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 17)));
        await _leave.ApproveAsync(r.Value);

        Assert.False((await _leave.CancelAsync(r.Value)).Succeeded);
    }
}
