using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The PRs to attempt (#874, ADR 0060), read from the database for the PR board, the lift page and the home page (#875):
/// the athlete's done sessions of the last 12 weeks, their records and the PRs they ignored, through <see cref="PrsToAttempt"/>.
/// </summary>
internal static class PrAttemptsReader
{
    /// <summary>The PRs to attempt, and the sessions their sets come from (to link them).</summary>
    public sealed record Read(IReadOnlyList<LiftPrsToAttempt> Lifts, IReadOnlyDictionary<Guid, Session> Sessions);

    /// <summary>
    /// The lifts with a PR to attempt, <see cref="PrsToAttempt.Of"/> order. <paramref name="liftId"/> keeps one lift.
    /// A lift an athlete added has no seed: it is read as a lift that is not a drop lift.
    /// </summary>
    public static async Task<Read> Load(ChalkerDbContext db, MovementCatalogue catalogue, DateOnly today, Guid? liftId = null)
    {
        var records = await db.RepMaxRecords.AsNoTracking().Where(r => liftId == null || r.MovementId == liftId).ToListAsync();
        if (records.Count == 0)
        {
            return new([], new Dictionary<Guid, Session>());
        }

        var recorded = records.Select(r => r.MovementId).Distinct().ToList();
        var lifts = (await db.Movements.AsNoTracking().Where(m => m.IsLift && recorded.Contains(m.Id)).ToListAsync())
            .ToDictionary(m => m.Id, m => m.IsSeeded && catalogue.Find(m.NameKey) is { Drop: true });
        var oldest = today.AddDays(-PrsToAttempt.WeeksRead * 7);
        var sessions = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn >= oldest && s.PerformedOn <= today)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .AsSplitQuery().ToListAsync();
        var dismissed = (await db.PrAttemptDismissals.AsNoTracking().ToListAsync())
            .ToDictionary(d => (d.MovementId, (int)d.Reps), d => d.EstimateKg);
        return new(PrsToAttempt.Of(sessions, records, lifts, today, dismissed), sessions.ToDictionary(s => s.Id));
    }

    /// <summary>The earliest plan of today or later that holds a Force set of the lift at one of its rep counts to attempt (#875).</summary>
    public static async Task<(Guid SessionId, DateOnly On)?> PlanHolding(ChalkerDbContext db, DateOnly today, Guid liftId, IReadOnlyList<PrToAttempt> attempts)
    {
        var reps = attempts.Select(a => (int)a.Reps).ToList();
        var plan = await db.Sessions.AsNoTracking().Where(s => s.IsPlanned && s.PerformedOn >= today)
            .Where(s => s.Parts.OfType<StrengthPart>().Any(p => p.Sets.Any(x => !x.IsWarmup && x.MovementId == liftId && reps.Contains(x.Reps))))
            .OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).ThenBy(s => s.Id)
            .Select(s => new { s.Id, s.PerformedOn }).FirstOrDefaultAsync();
        return plan is null ? null : (plan.Id, plan.PerformedOn);
    }
}
