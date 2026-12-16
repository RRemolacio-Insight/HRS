using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Data;

public class HrDbContext(DbContextOptions<HrDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<JobOpening> JobOpenings => Set<JobOpening>();
    public DbSet<Candidate> Candidates => Set<Candidate>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Employee>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.EmployeeNumber).IsUnique();
            e.HasOne(x => x.Department)
                .WithMany(d => d.Employees)
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Manager)
                .WithMany(m => m.DirectReports)
                .HasForeignKey(x => x.ManagerId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        });

        model.Entity<Department>(d =>
        {
            d.HasIndex(x => x.Code).IsUnique();
            d.HasOne(x => x.Lead)
                .WithMany()
                .HasForeignKey(x => x.LeadId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<LeaveRequest>(l =>
        {
            l.HasOne(x => x.Employee)
                .WithMany(e => e.LeaveRequests)
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
            l.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            l.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            l.HasIndex(x => new { x.EmployeeId, x.StartDate });
        });

        model.Entity<JobOpening>(j =>
        {
            j.HasOne(x => x.Department)
                .WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);
            j.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        });

        model.Entity<Candidate>(c =>
        {
            c.HasOne(x => x.JobOpening)
                .WithMany(j => j.Candidates)
                .HasForeignKey(x => x.JobOpeningId)
                .OnDelete(DeleteBehavior.Cascade);
            c.Property(x => x.Stage).HasConversion<string>().HasMaxLength(16);
        });
    }
}
