using System.ComponentModel.DataAnnotations;

namespace HRSystem.Domain;

public class Department
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(60)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Code is required.")]
    [StringLength(4, MinimumLength = 2, ErrorMessage = "Use a 2–4 letter code.")]
    [RegularExpression("^[A-Za-z]+$", ErrorMessage = "Letters only.")]
    public string Code { get; set; } = "";

    [StringLength(240)]
    public string? Description { get; set; }

    public int? LeadId { get; set; }
    public Employee? Lead { get; set; }

    public List<Employee> Employees { get; set; } = [];
}
