using System.ComponentModel.DataAnnotations;

namespace HRSystem.Domain;

public class JobOpening
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(80)]
    public string Title { get; set; } = "";

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    [StringLength(80)]
    public string? Location { get; set; }

    public OpeningStatus Status { get; set; } = OpeningStatus.Open;
    public DateOnly OpenedOn { get; set; }

    public List<Candidate> Candidates { get; set; } = [];
}

public class Candidate
{
    public int Id { get; set; }

    public int JobOpeningId { get; set; }
    public JobOpening? JobOpening { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(120)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(120)]
    public string Email { get; set; } = "";

    [StringLength(40)]
    public string? Source { get; set; }

    public CandidateStage Stage { get; set; } = CandidateStage.Applied;
    public DateOnly AppliedOn { get; set; }
    public DateOnly StageChangedOn { get; set; }
}
