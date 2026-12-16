using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Tests;

/// <summary>In-memory SQLite database shared across contexts for one test.</summary>
public sealed class TestDb : IDbContextFactory<HrDbContext>, IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<HrDbContext> _options;

    public TestDb()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<HrDbContext>().UseSqlite(_connection).Options;
        using var db = CreateDbContext();
        db.Database.EnsureCreated();
    }

    public HrDbContext CreateDbContext() => new(_options);

    public Employee AddPerson(string first, int? managerId = null, DateOnly? hired = null)
    {
        using var db = CreateDbContext();
        var e = new Employee
        {
            EmployeeNumber = $"E-{Guid.NewGuid().ToString("N")[..6]}",
            FirstName = first,
            LastName = "Test",
            Email = $"{first.ToLowerInvariant()}@test.dev",
            JobTitle = "Engineer",
            ManagerId = managerId,
            HireDate = hired ?? new DateOnly(2020, 1, 6)
        };
        db.Employees.Add(e);
        db.SaveChanges();
        return e;
    }

    public void Dispose() => _connection.Dispose();
}

public sealed class FixedClock(DateTime localNow) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(localNow, DateTimeKind.Utc));
}
