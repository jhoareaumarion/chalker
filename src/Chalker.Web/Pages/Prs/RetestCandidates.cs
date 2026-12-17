using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The lifts worth retesting (#614, #623, ADR 0048), read from the database for the home page and the PR session picker:
/// the same records and trainings, the same rule (<see cref="PrRetests"/>).
/// </summary>
internal static class RetestCandidates
{
    /// <summary>
    /// The candidates of <see cref="PrRetests.Of"/> among the lifts the PR session picker shows, and a drop lift at 1 only.
    /// The trainings are the done sessions since the oldest PR: a Force set that is not a warm-up, or a Renfo planned for the lift.
    /// </summary>
    public static async Task<IReadOnlyList<PrRetests.Candidate>> Load(ChalkerDbContext db, MovementCatalogue catalogue, DateOnly today)
    {
        var lifts = (await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync()).Where(m => m.IsSeeded)
            .Select(m => (Lift: m, Seed: catalogue.Find(m.NameKey)))
            .Where(l => l.Seed is { IsLift: true })
            .ToDictionary(l => l.Lift.Id, l => l.Seed!);
        var records = (await db.RepMaxRecords.AsNoTracking().ToListAsync()).Where(r => lifts.TryGetValue(r.MovementId, out var seed) && (!seed.Drop || r.Reps == 1)).ToList();
        var since = records.Select(r => r.PerformedOn).DefaultIfEmpty(today).Min();
        if (since > today.AddDays(-PrRetests.MinAgeDays))
        {
            return [];
        }

        var done = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn > since && s.PerformedOn <= today)
            .Select(s => new { s.Id, s.PerformedOn, s.PlannedLifts, Force = s.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Where(x => !x.IsWarmup).Select(x => x.MovementId).Distinct().ToList() })
            .ToListAsync();
        var trained = done.SelectMany(s => s.Force.Select(l => new PrRetests.Training(s.Id, s.PerformedOn, l, false))
            .Concat(s.PlannedLifts.Select(l => new PrRetests.Training(s.Id, s.PerformedOn, l, true))));
        return PrRetests.Of(records, trained, today);
    }

    /// <summary>The age of a candidate's PR in months, as the home page and the picker say it.</summary>
    public static int Months(PrRetests.Candidate candidate, DateOnly today) => (int)Math.Round((today.DayNumber - candidate.Pr.PerformedOn.DayNumber) / 30.44);
}
