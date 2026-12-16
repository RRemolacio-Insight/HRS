namespace HRSystem.Domain;

public enum EmploymentType { FullTime, PartTime, Contractor }

public enum EmploymentStatus { Active, OnLeave, Terminated }

public enum LeaveType { Vacation, Sick, Parental, Unpaid }

public enum LeaveStatus { Pending, Approved, Declined, Cancelled }

public enum OpeningStatus { Open, OnHold, Closed }

public enum CandidateStage { Applied, Screening, Interview, Offer, Hired, Rejected }

public static class EnumLabels
{
    public static string Label(this EmploymentType value) => value switch
    {
        EmploymentType.FullTime => "Full-time",
        EmploymentType.PartTime => "Part-time",
        _ => "Contractor"
    };

    public static string Label(this EmploymentStatus value) => value switch
    {
        EmploymentStatus.OnLeave => "On leave",
        _ => value.ToString()
    };

    public static string Label(this OpeningStatus value) => value switch
    {
        OpeningStatus.OnHold => "On hold",
        _ => value.ToString()
    };

    public static string Label(this LeaveType value) => value switch
    {
        LeaveType.Sick => "Sick leave",
        LeaveType.Parental => "Parental",
        LeaveType.Unpaid => "Unpaid",
        _ => "Vacation"
    };
}
