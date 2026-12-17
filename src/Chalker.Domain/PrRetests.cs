namespace Chalker.Domain;

/// <summary>
/// The lifts worth retesting (#614, #623, ADR 0048): a lift and a rep count whose current PR is old and that the athlete
/// trained since. Derived on each view from the records and the done sessions, never stored.
/// </summary>
public static class PrRetests
{
    /// <summary>A PR is old enough to retest at 12 weeks: the low end of the 3 to 6 months of the research (a convention, ADR 0048).</summary>
    public const int MinAgeDays = 12 * 7;

    /// <summary>The done sessions with a Force part of the lift, after the PR, that count as training (a convention, ADR 0048).</summary>
    public const int MinSessions = 3;

    /// <summary>
    /// One lift trained in one done session on <paramref name="On"/>: a Force part of the lift with a set that is not a
    /// warm-up, or (<paramref name="Renfo"/>) a Renfo planned for it (ADR 0046).
    /// </summary>
    public sealed record Training(Guid SessionId, DateOnly On, Guid LiftId, bool Renfo);

    /// <summary>A lift and rep count to retest: its current PR and the day it was last trained since.</summary>
    public sealed record Candidate(Guid LiftId, int Reps, RepMaxRecord Pr, DateOnly LastTrained);

    /// <summary>
    /// The candidates among <paramref name="records"/> (rep counts 1, 3 and 5), the one trained most recently first,
    /// then the oldest PR, then the lowest rep count. The caller keeps in <paramref name="records"/> only the lifts and
    /// rep counts it can offer.
    /// </summary>
    public static IReadOnlyList<Candidate> Of(IEnumerable<RepMaxRecord> records, IEnumerable<Training> trained, DateOnly today)
    {
        var byLift = trained.ToLookup(t => t.LiftId);
        var candidates = new List<Candidate>();
        foreach (var group in records.GroupBy(r => (r.MovementId, Reps: (int)r.Reps)))
        {
            var pr = PrRules.CurrentPr(group)!;
            if (today.DayNumber - pr.PerformedOn.DayNumber < MinAgeDays)
            {
                continue;
            }

            var since = byLift[group.Key.MovementId].Where(t => t.On > pr.PerformedOn).ToList();
            if (since.Count > 0 && (since.Any(t => t.Renfo) || since.Where(t => !t.Renfo).Select(t => t.SessionId).Distinct().Count() >= MinSessions))
            {
                candidates.Add(new Candidate(group.Key.MovementId, group.Key.Reps, pr, since.Max(t => t.On)));
            }
        }

        return [.. candidates.OrderByDescending(c => c.LastTrained).ThenBy(c => c.Pr.PerformedOn).ThenBy(c => c.Reps)];
    }
}
