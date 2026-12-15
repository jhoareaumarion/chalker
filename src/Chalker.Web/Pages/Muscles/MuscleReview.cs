using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Muscles;

/// <summary>
/// What the muscle review (ADR 0039) is made of, for the athlete the query filter holds (ADR 0005): the estimated fatigue
/// (#374) and the weekly volume (#387) of each muscle, derived from the done sessions of the last 21 days and never stored.
/// A plan has worked no muscle yet (ADR 0029).
/// </summary>
internal sealed record MuscleReview(bool HasSessions, int HistoryDays, IReadOnlyDictionary<string, decimal> Volume, IReadOnlyDictionary<string, decimal> Fatigue)
{
    /// <summary>The volume is averaged over fewer days than its window: it is provisional.</summary>
    public bool Provisional => HistoryDays < MuscleVolume.Days;

    /// <summary>The muscles to strengthen first; null when none, and always null without a done session.</summary>
    public MuscleLevels? Priority => HasSessions ? MusclePriority.Levels(Volume, Fatigue) : null;

    public static async Task<MuscleReview> Load(ChalkerDbContext db, MovementCatalogue movements, ChalkerSettings settings, DateOnly today)
    {
        var firstDone = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned).MinAsync(s => (DateOnly?)s.PerformedOn);
        if (firstDone is not { } first)
        {
            return new MuscleReview(false, 0, new Dictionary<string, decimal>(), new Dictionary<string, decimal>());
        }

        var historyDays = MuscleVolume.HistoryDays(first, today);
        var from = today.AddDays(1 - MuscleVolume.Days);
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => !s.IsPlanned && s.PerformedOn >= from && s.PerformedOn <= today)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .ToListAsync();

        // Each session is scored with my records as of its date.
        var map = await SessionMap.Load(db, movements, settings.WarmupEnabled);
        var scores = sessions.Select(s => (s.PerformedOn, map.Scores(s.Parts, s.PerformedOn))).ToList();
        return new MuscleReview(true, historyDays, MuscleVolume.Of(scores, today, historyDays), MuscleFatigue.Estimate(scores, today));
    }
}
