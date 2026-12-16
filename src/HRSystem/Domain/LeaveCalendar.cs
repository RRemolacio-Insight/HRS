namespace HRSystem.Domain;

public static class LeaveCalendar
{
    /// <summary>Counts Monday–Friday days in the inclusive range.</summary>
    public static int WorkingDays(DateOnly start, DateOnly end)
    {
        if (end < start) return 0;
        var count = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) count++;
        }
        return count;
    }

    /// <summary>Annual allowance in working days, or null when the type is not capped.</summary>
    public static int? AnnualAllowance(LeaveType type) => type switch
    {
        LeaveType.Vacation => 20,
        LeaveType.Sick => 10,
        _ => null
    };

    public static bool Overlaps(DateOnly aStart, DateOnly aEnd, DateOnly bStart, DateOnly bEnd) =>
        aStart <= bEnd && bStart <= aEnd;
}
