using System.ComponentModel.DataAnnotations;

namespace HRSystem.Domain;

public class LeaveRequest
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public LeaveType Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>Working days (Mon–Fri) covered by the request.</summary>
    public int Days { get; set; }

    [StringLength(280)]
    public string? Note { get; set; }

    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    public DateTime RequestedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
}
