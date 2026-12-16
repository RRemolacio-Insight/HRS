using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRSystem.Domain;

public class Employee
{
    public int Id { get; set; }

    [StringLength(12)]
    public string EmployeeNumber { get; set; } = "";

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(60)]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(60)]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Work email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(120)]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(30)]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Job title is required.")]
    [StringLength(80)]
    public string JobTitle { get; set; } = "";

    [StringLength(80)]
    public string? Location { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public int? ManagerId { get; set; }
    public Employee? Manager { get; set; }
    public List<Employee> DirectReports { get; set; } = [];

    public DateOnly HireDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? TerminationDate { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;
    public EmploymentStatus Status { get; set; } = EmploymentStatus.Active;

    [Range(0, 10_000_000, ErrorMessage = "Salary must be between 0 and 10,000,000.")]
    public int AnnualSalary { get; set; }

    public List<LeaveRequest> LeaveRequests { get; set; } = [];

    [NotMapped]
    public string FullName => $"{FirstName} {LastName}".Trim();

    [NotMapped]
    public string Initials =>
        $"{FirstName.FirstOrDefault()}{LastName.FirstOrDefault()}".ToUpperInvariant();
}
