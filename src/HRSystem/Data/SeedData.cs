using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Data;

/// <summary>Creates the database and fills it with a believable demo organisation.</summary>
public static class SeedData
{
    private sealed record DeptSpec(string Name, string Code, string Description, string LeadTitle, string[] Titles, int Size);

    private static readonly DeptSpec[] Departments =
    [
        new("Engineering", "ENG", "Builds and runs the product platform.", "VP of Engineering",
            ["Senior Software Engineer", "Software Engineer", "Staff Engineer", "Site Reliability Engineer", "QA Engineer"], 11),
        new("Product", "PRD", "Owns roadmap, discovery and product analytics.", "Head of Product",
            ["Product Manager", "Senior Product Manager", "Product Analyst"], 5),
        new("Design", "DSN", "Product, brand and research.", "Design Director",
            ["Product Designer", "Senior Product Designer", "UX Researcher"], 4),
        new("Sales", "SAL", "New business across APAC and EMEA.", "Head of Sales",
            ["Account Executive", "Sales Development Rep", "Solutions Consultant"], 7),
        new("Customer Success", "CS", "Onboarding, support and renewals.", "Director of Customer Success",
            ["Customer Success Manager", "Support Specialist", "Implementation Lead"], 6),
        new("People", "PPL", "Hiring, culture and employee experience.", "Head of People",
            ["People Partner", "Talent Partner", "People Operations Coordinator"], 4),
        new("Finance", "FIN", "Accounting, payroll and planning.", "Finance Director",
            ["Financial Analyst", "Payroll Specialist", "Accountant"], 4),
    ];

    private static readonly string[] FirstNames =
    [
        "Amara", "Bea", "Carlo", "Dana", "Elif", "Farid", "Grace", "Hiro", "Isla", "Jonah",
        "Kavya", "Liam", "Mara", "Nikhil", "Olu", "Paolo", "Quinn", "Rosa", "Sofia", "Tomás",
        "Uma", "Viktor", "Wen", "Ximena", "Yusuf", "Zoe", "Aiko", "Ben", "Chloe", "Diego",
        "Erin", "Felix", "Gia", "Hana", "Ivan", "Jia", "Kai", "Lena", "Mateo", "Nora",
        "Omar", "Priya", "Rafael", "Sana", "Theo", "Vera", "Will", "Yara"
    ];

    private static readonly string[] LastNames =
    [
        "Okafor", "Santos", "Reyes", "Whitfield", "Yilmaz", "Haddad", "Lim", "Tanaka", "MacLeod", "Brandt",
        "Iyer", "O'Connell", "Dela Cruz", "Rao", "Adeyemi", "Moretti", "Fischer", "Navarro", "Petrov", "Alvarez",
        "Nair", "Kowalski", "Zhang", "Ortiz", "Demir", "Laurent", "Sato", "Carter", "Dubois", "Herrera",
        "Byrne", "Lindqvist", "Bianchi", "Kim", "Novak", "Chen", "Mendoza", "Vogel", "Castillo", "Hughes",
        "Farouk", "Sharma", "Aquino", "Malik", "Andersen", "Costa", "Turner", "Mansour"
    ];

    private static readonly string[] Locations = ["Manila", "Singapore", "Sydney", "London", "Remote"];

    public static async Task InitializeAsync(HrDbContext db, DateOnly today, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        if (await db.Employees.AnyAsync(ct)) return;

        var rng = new Random(20261216);
        var nameIndex = 0;
        var number = 1001;

        Employee NewPerson(string title, Department? dept, Employee? manager, int minYears, int salaryBase)
        {
            var first = FirstNames[nameIndex];
            var last = LastNames[(nameIndex * 7) % LastNames.Length];
            nameIndex++;
            var slug = $"{first}.{last}".ToLowerInvariant().Replace(" ", "").Replace("'", "").Replace("á", "a");
            var tenureDays = rng.Next(minYears * 365, (minYears + 5) * 365);
            return new Employee
            {
                EmployeeNumber = $"E-{number++}",
                FirstName = first,
                LastName = last,
                Email = $"{slug}@northwind.work",
                Phone = $"+63 9{rng.Next(10, 99)} {rng.Next(100, 999)} {rng.Next(1000, 9999)}",
                JobTitle = title,
                Department = dept,
                Manager = manager,
                Location = Locations[rng.Next(Locations.Length)],
                HireDate = today.AddDays(-tenureDays),
                EmploymentType = rng.NextDouble() switch { < 0.85 => EmploymentType.FullTime, < 0.94 => EmploymentType.PartTime, _ => EmploymentType.Contractor },
                AnnualSalary = (int)Math.Round((salaryBase + rng.Next(0, 40_000)) / 500.0) * 500
            };
        }

        var depts = Departments.ToDictionary(
            s => s.Code,
            s => new Department { Name = s.Name, Code = s.Code, Description = s.Description });
        db.Departments.AddRange(depts.Values);

        var ceo = NewPerson("Chief Executive Officer", null, null, 5, 240_000);
        ceo.Location = "Singapore";
        db.Employees.Add(ceo);

        var everyone = new List<Employee> { ceo };
        var leads = new Dictionary<Department, Employee>();
        foreach (var spec in Departments)
        {
            var dept = depts[spec.Code];
            var lead = NewPerson(spec.LeadTitle, dept, ceo, 3, 160_000);
            leads[dept] = lead;
            everyone.Add(lead);

            for (var i = 0; i < spec.Size - 1; i++)
            {
                var title = spec.Titles[i % spec.Titles.Length];
                var salary = title.StartsWith("Senior") || title.StartsWith("Staff") ? 110_000 : 70_000;
                var minYears = i < 2 ? 1 : 0;
                everyone.Add(NewPerson(title, dept, lead, minYears, salary));
            }
        }

        // A few recent starters keep the "new hires" view interesting.
        everyone[^1].HireDate = today.AddDays(-9);
        everyone[^8].HireDate = today.AddDays(-23);
        everyone[^15].HireDate = today.AddDays(-41);
        everyone[17].Status = EmploymentStatus.OnLeave;
        everyone[30].Status = EmploymentStatus.Terminated;
        everyone[30].TerminationDate = today.AddDays(-60);

        db.Employees.AddRange(everyone);
        await db.SaveChangesAsync(ct);

        // Leads are set after the first save to break the Department <-> Employee insert cycle.
        foreach (var (dept, lead) in leads) dept.LeadId = lead.Id;
        await db.SaveChangesAsync(ct);

        SeedLeave(db, everyone.Where(e => e.Status != EmploymentStatus.Terminated).ToList(), today, rng);
        SeedHiring(db, depts, today, rng);
        await db.SaveChangesAsync(ct);
    }

    private static void SeedLeave(HrDbContext db, List<Employee> people, DateOnly today, Random rng)
    {
        var yearStart = new DateOnly(today.Year, 1, 1);
        var requestedAt = today.ToDateTime(new TimeOnly(9, 0));

        LeaveRequest Make(Employee e, LeaveType type, DateOnly start, int length, LeaveStatus status, string? note = null)
        {
            var end = start.AddDays(length - 1);
            return new LeaveRequest
            {
                EmployeeId = e.Id,
                Type = type,
                StartDate = start,
                EndDate = end,
                Days = LeaveCalendar.WorkingDays(start, end),
                Status = status,
                Note = note,
                RequestedAt = start.AddDays(-rng.Next(7, 30)).ToDateTime(new TimeOnly(10, 30)),
                DecidedAt = status is LeaveStatus.Approved or LeaveStatus.Declined
                    ? start.AddDays(-rng.Next(1, 6)).ToDateTime(new TimeOnly(14, 0))
                    : null
            };
        }

        static DateOnly NextWeekday(DateOnly d)
        {
            while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
            return d;
        }

        var requests = new List<LeaveRequest>();

        // History earlier in the year, spaced apart so nothing overlaps.
        foreach (var person in people)
        {
            var trips = rng.Next(0, 3);
            for (var t = 0; t < trips; t++)
            {
                var monthOffset = t * 4 + rng.Next(0, 3);
                var start = NextWeekday(yearStart.AddMonths(monthOffset).AddDays(rng.Next(0, 20)));
                if (start.AddDays(14) >= today) continue;
                var type = rng.NextDouble() < 0.75 ? LeaveType.Vacation : LeaveType.Sick;
                var length = type == LeaveType.Vacation ? rng.Next(2, 7) : rng.Next(1, 3);
                requests.Add(Make(person, type, start, length, LeaveStatus.Approved));
            }
        }

        // People out right now, so the overview has something to show.
        var thisWeek = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        requests.Add(Make(people[3], LeaveType.Vacation, thisWeek, 5, LeaveStatus.Approved, "Family trip to Cebu"));
        requests.Add(Make(people[12], LeaveType.Sick, NextWeekday(today), 2, LeaveStatus.Approved));
        requests.Add(Make(people[25], LeaveType.Vacation, NextWeekday(today.AddDays(-1)), 3, LeaveStatus.Approved));

        // Upcoming approved and pending requests.
        requests.Add(Make(people[8], LeaveType.Vacation, NextWeekday(today.AddDays(6)), 6, LeaveStatus.Approved, "Year-end break"));
        requests.Add(Make(people[19], LeaveType.Vacation, NextWeekday(today.AddDays(9)), 4, LeaveStatus.Approved));
        requests.Add(Make(people[33], LeaveType.Parental, NextWeekday(today.AddDays(20)), 60, LeaveStatus.Approved, "Parental leave"));
        requests.Add(Make(people[5], LeaveType.Vacation, NextWeekday(today.AddDays(12)), 3, LeaveStatus.Pending, "Visiting family"));
        requests.Add(Make(people[14], LeaveType.Vacation, NextWeekday(today.AddDays(16)), 5, LeaveStatus.Pending));
        requests.Add(Make(people[22], LeaveType.Unpaid, NextWeekday(today.AddDays(30)), 10, LeaveStatus.Pending, "Sabbatical — moving house"));
        requests.Add(Make(people[28], LeaveType.Sick, NextWeekday(today.AddDays(2)), 1, LeaveStatus.Pending, "Dental surgery"));
        requests.Add(Make(people[38], LeaveType.Vacation, NextWeekday(today.AddDays(4)), 2, LeaveStatus.Declined, "Clashes with launch"));

        foreach (var r in requests.Where(r => r.Status == LeaveStatus.Pending)) r.RequestedAt = requestedAt.AddHours(-rng.Next(2, 72));
        db.LeaveRequests.AddRange(requests);
    }

    private static void SeedHiring(HrDbContext db, Dictionary<string, Department> depts, DateOnly today, Random rng)
    {
        var openings = new[]
        {
            new JobOpening { Title = "Senior Backend Engineer", Department = depts["ENG"], Location = "Manila", OpenedOn = today.AddDays(-34) },
            new JobOpening { Title = "Product Designer", Department = depts["DSN"], Location = "Remote", OpenedOn = today.AddDays(-21) },
            new JobOpening { Title = "Account Executive, ANZ", Department = depts["SAL"], Location = "Sydney", OpenedOn = today.AddDays(-12) },
            new JobOpening { Title = "Payroll Specialist", Department = depts["FIN"], Location = "Singapore", OpenedOn = today.AddDays(-50), Status = OpeningStatus.OnHold },
            new JobOpening { Title = "Support Specialist", Department = depts["CS"], Location = "Manila", OpenedOn = today.AddDays(-80), Status = OpeningStatus.Closed },
        };
        db.JobOpenings.AddRange(openings);

        string[] names =
        [
            "Adrian Velasco", "Bianca Ferrer", "Cheng Wei", "Daniela Ruiz", "Ethan Park", "Fatima Zahra",
            "Gabriel Sousa", "Hannah Okoro", "Ines Marquez", "Jun Matsuda", "Keira Walsh", "Leo Kaplan",
            "Maya Goldberg", "Noah Fernandes", "Olivia Brooks", "Pedro Lacson", "Ruth Mensah", "Samir Qureshi",
            "Tara Gill", "Uriel Domingo", "Valentina Russo", "Wesley Tan"
        ];
        string[] sources = ["Referral", "LinkedIn", "Careers page", "Agency", "Event"];
        CandidateStage[] stages =
        [
            CandidateStage.Applied, CandidateStage.Applied, CandidateStage.Screening, CandidateStage.Screening,
            CandidateStage.Interview, CandidateStage.Interview, CandidateStage.Offer, CandidateStage.Rejected
        ];

        for (var i = 0; i < names.Length; i++)
        {
            var opening = openings[i % 4];
            var applied = today.AddDays(-rng.Next(1, 30));
            db.Candidates.Add(new Candidate
            {
                JobOpening = opening,
                FullName = names[i],
                Email = $"{names[i].ToLowerInvariant().Replace(' ', '.')}@mail.com",
                Source = sources[rng.Next(sources.Length)],
                Stage = stages[rng.Next(stages.Length)],
                AppliedOn = applied,
                StageChangedOn = applied.AddDays(rng.Next(0, Math.Max(1, today.DayNumber - applied.DayNumber)))
            });
        }

        db.Candidates.Add(new Candidate
        {
            JobOpening = openings[4], FullName = "Yvonne Bautista", Email = "yvonne.bautista@mail.com",
            Source = "Referral", Stage = CandidateStage.Hired, AppliedOn = today.AddDays(-70), StageChangedOn = today.AddDays(-45)
        });
    }
}
