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
internal sealed record MuscleReview(
    bool HasSessions,
    int HistoryDays,
    IReadOnlyDictionary<string, decimal> Volume,
    IReadOnlyDictionary<string, decimal> Fatigue,
    IReadOnlyDictionary<string, IReadOnlyList<MuscleReview.WorkedSession>> Worked)
{
    /// <summary>A movement that worked a muscle in a session, with its score for that muscle; principal when the catalogue says so.</summary>
    public sealed record WorkedMovement(string Name, bool Principal, decimal Score);

    /// <summary>A session that worked a muscle: its score for that muscle and the movements that gave it.</summary>
    public sealed record WorkedSession(Guid Id, DateOnly PerformedOn, TimeOnly PerformedAt, decimal Score, IReadOnlyList<WorkedMovement> Movements);

    /// <summary>The volume is averaged over fewer days than its window: it is provisional.</summary>
    public bool Provisional => HistoryDays < MuscleVolume.Days;

    /// <summary>The muscles to strengthen first; null when none, and always null without a done session.</summary>
    public MuscleLevels? Priority => HasSessions ? MusclePriority.Levels(Volume, Fatigue) : null;

    public static async Task<MuscleReview> Load(ChalkerDbContext db, MovementCatalogue movements, ChalkerSettings settings, DateOnly today)
    {
        var firstDone = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned).MinAsync(s => (DateOnly?)s.PerformedOn);
        if (firstDone is not { } first)
        {
            return new MuscleReview(false, 0, new Dictionary<string, decimal>(), new Dictionary<string, decimal>(), new Dictionary<string, IReadOnlyList<WorkedSession>>());
        }

        var historyDays = MuscleVolume.HistoryDays(first, today);
        var from = today.AddDays(1 - MuscleVolume.Days);
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => !s.IsPlanned && s.PerformedOn >= from && s.PerformedOn <= today)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .ToListAsync();

        // Each session is scored with my records as of its date; most recent first, so that each muscle lists them so.
        var map = await SessionMap.Load(db, movements, settings.WarmupEnabled);
        var worked = MovementCatalogue.Muscles.ToDictionary(m => m, _ => new List<WorkedSession>(), StringComparer.Ordinal);
        var scores = new List<(DateOnly PerformedOn, IReadOnlyDictionary<string, decimal> Scores)>();
        foreach (var session in sessions.OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt))
        {
            var work = map.Work(session.Parts, session.PerformedOn);
            scores.Add((session.PerformedOn, work.SelectMany(w => w.Scores).GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Sum(s => s.Value), StringComparer.Ordinal)));
            foreach (var muscle in MovementCatalogue.Muscles)
            {
                var moves = work.Where(w => w.Scores.GetValueOrDefault(muscle) > 0)
                    .Select(w => new WorkedMovement(map.NameOf(w.MovementId), map.LevelsOf(w.MovementId)?.Principal.Contains(muscle) == true, w.Scores[muscle]))
                    .OrderByDescending(m => m.Score).ToList();
                if (moves.Count > 0)
                {
                    worked[muscle].Add(new WorkedSession(session.Id, session.PerformedOn, session.PerformedAt, moves.Sum(m => m.Score), moves));
                }
            }
        }

        return new MuscleReview(
            true,
            historyDays,
            MuscleVolume.Of(scores, today, historyDays),
            MuscleFatigue.Estimate(scores, today),
            worked.ToDictionary(w => w.Key, w => (IReadOnlyList<WorkedSession>)w.Value, StringComparer.Ordinal));
    }
}
