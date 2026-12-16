using HRSystem.Data;
using HRSystem.Domain;
using Microsoft.EntityFrameworkCore;

namespace HRSystem.Services;

public class RecruitingService(IDbContextFactory<HrDbContext> dbFactory, TimeProvider clock)
{
    public static readonly CandidateStage[] PipelineStages =
        [CandidateStage.Applied, CandidateStage.Screening, CandidateStage.Interview, CandidateStage.Offer, CandidateStage.Hired];

    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    public async Task<List<JobOpening>> OpeningsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var openings = await db.JobOpenings.AsNoTracking()
            .Include(j => j.Department)
            .Include(j => j.Candidates)
            .ToListAsync(ct);
        return openings.OrderBy(j => j.Status).ThenByDescending(j => j.OpenedOn).ToList();
    }

    public async Task<OperationResult> MoveAsync(int candidateId, CandidateStage stage, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var candidate = await db.Candidates.Include(c => c.JobOpening).FirstOrDefaultAsync(c => c.Id == candidateId, ct);
        if (candidate is null) return OperationResult.Fail("Candidate not found.");
        if (candidate.JobOpening!.Status == OpeningStatus.Closed)
            return OperationResult.Fail("This role is closed. Reopen it to move candidates.");

        candidate.Stage = stage;
        candidate.StageChangedOn = Today;
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    public async Task<OperationResult> AddCandidateAsync(Candidate input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var opening = await db.JobOpenings.FirstOrDefaultAsync(j => j.Id == input.JobOpeningId, ct);
        if (opening is null) return OperationResult.Fail("Choose a role.");
        if (opening.Status != OpeningStatus.Open) return OperationResult.Fail($"{opening.Title} isn't accepting candidates.");

        var email = input.Email.Trim().ToLowerInvariant();
        if (await db.Candidates.AnyAsync(c => c.JobOpeningId == opening.Id && c.Email == email, ct))
            return OperationResult.Fail("That candidate has already applied for this role.");

        db.Candidates.Add(new Candidate
        {
            JobOpeningId = opening.Id,
            FullName = input.FullName.Trim(),
            Email = email,
            Source = string.IsNullOrWhiteSpace(input.Source) ? null : input.Source.Trim(),
            Stage = CandidateStage.Applied,
            AppliedOn = Today,
            StageChangedOn = Today
        });
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    public async Task<OperationResult> AddOpeningAsync(JobOpening input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.JobOpenings.Add(new JobOpening
        {
            Title = input.Title.Trim(),
            DepartmentId = input.DepartmentId,
            Location = string.IsNullOrWhiteSpace(input.Location) ? null : input.Location.Trim(),
            Status = OpeningStatus.Open,
            OpenedOn = Today
        });
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }

    public async Task<OperationResult> SetOpeningStatusAsync(int openingId, OpeningStatus status, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var opening = await db.JobOpenings.FirstOrDefaultAsync(j => j.Id == openingId, ct);
        if (opening is null) return OperationResult.Fail("Role not found.");
        opening.Status = status;
        await db.SaveChangesAsync(ct);
        return OperationResult.Ok();
    }
}
