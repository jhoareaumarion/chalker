namespace Chalker.Domain;

/// <summary>
/// A Force set heavier than the athlete's PR becomes a record by itself (#545, ADR 0045): which sets, which records
/// a save removes, which sets of older sessions are offered, and which set of a session is marked as the PR.
/// </summary>
public static class AutomaticPrs
{
    /// <summary>What saving a done session does to its records.</summary>
    public sealed record Outcome(IReadOnlyList<RepMaxRecord> Removed, IReadOnlyList<RepMaxRecord> Added);

    /// <summary>A set of an older session that would have been recorded: <see cref="PrAtDate"/> is the PR it beats, null for a first record.</summary>
    public sealed record Offer(Session Session, StrengthPart Part, StrengthSet Set, decimal? PrAtDate);

    /// <summary>
    /// The records a done session saved again keeps in step: a record linked to the session goes when no Force set,
    /// done and not a warm-up, has its lift and reps with at least its load; then, for each lift and rep count of 1, 3
    /// or 5, the heaviest such set strictly heavier than the PR on the session's date becomes a record, linked to it.
    /// <paramref name="records"/> holds the athlete's records of the lifts concerned and those linked to the session.
    /// </summary>
    public static Outcome Apply(Session session, IReadOnlyCollection<RepMaxRecord> records, DateTimeOffset now)
    {
        if (session.IsPlanned)
        {
            return new([], []);
        }

        var sets = Sets(session).ToList();
        var removed = records
            .Where(r => r.SessionId == session.Id && !sets.Any(s => s.MovementId == r.MovementId && s.Reps == r.Reps && s.LoadKg >= r.LoadKg))
            .ToList();
        var kept = records.Except(removed).ToList();
        var added = new List<RepMaxRecord>();
        foreach (var heaviest in Heaviest(sets))
        {
            var pr = PrRules.CurrentPr(kept.Where(r => r.MovementId == heaviest.MovementId && r.Reps == heaviest.Reps && r.PerformedOn <= session.PerformedOn));
            if ((pr is null || heaviest.LoadKg > pr.LoadKg) && Create(session, heaviest, now, celebrate: true) is { } record)
            {
                added.Add(record);
            }
        }

        return new(removed, added);
    }

    /// <summary>
    /// The Force sets of done sessions that would have been recorded, oldest session first: the heaviest set of a lift
    /// and rep count, strictly heavier than the PR on the session's date, not declined.
    /// </summary>
    public static IReadOnlyList<Offer> Offers(IEnumerable<Session> sessions, IReadOnlyCollection<RepMaxRecord> records) =>
    [
        .. sessions.Where(s => !s.IsPlanned).OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt)
            .SelectMany(session => OffersOf(session, records)),
    ];

    /// <summary>The offers of one session.</summary>
    public static IEnumerable<Offer> OffersOf(Session session, IReadOnlyCollection<RepMaxRecord> records)
    {
        if (session.IsPlanned)
        {
            yield break;
        }

        foreach (var set in Heaviest(Sets(session)).Where(s => !s.PrDeclined))
        {
            var pr = PrRules.CurrentPr(records.Where(r => r.MovementId == set.MovementId && r.Reps == set.Reps && r.PerformedOn <= session.PerformedOn));
            if (pr is null || set.LoadKg > pr.LoadKg)
            {
                yield return new(session, session.Parts.OfType<StrengthPart>().First(p => p.Sets.Contains(set)), set, pr?.LoadKg);
            }
        }
    }

    /// <summary>
    /// The record a set becomes, linked to its session; null when its load is not a valid record. Only a record saved
    /// with the session is <paramref name="celebrate"/>d by the notification of 19:00 (#567); one added from an offer is not.
    /// </summary>
    public static RepMaxRecord? Create(Session session, StrengthSet set, DateTimeOffset now, bool celebrate = false)
    {
        var load = set.LoadKg.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var (value, _) = RepMaxInput.Validate(set.Reps, load, session.PerformedOn, null, session.PerformedOn);
        return value is null ? null : RepMaxRecord.Create(set.MovementId, value, now, session.Id, celebrate);
    }

    /// <summary>
    /// The sets of the session to mark « PR » (#545): for each record linked to the session that is the current PR of
    /// its lift and rep count among <paramref name="records"/>, the first set, in position order, of that lift, reps and load.
    /// </summary>
    public static IReadOnlySet<Guid> Marked(Session session, IReadOnlyCollection<RepMaxRecord> records)
    {
        var marked = new HashSet<Guid>();
        var sets = session.Parts.OrderBy(p => p.Position).OfType<StrengthPart>().SelectMany(p => p.Sets.OrderBy(s => s.Position)).ToList();
        foreach (var linked in records.Where(r => r.SessionId == session.Id))
        {
            var current = PrRules.CurrentPr(records.Where(r => r.MovementId == linked.MovementId && r.Reps == linked.Reps));
            if (current?.Id == linked.Id && sets.FirstOrDefault(s => !s.IsWarmup && s.MovementId == linked.MovementId && s.Reps == linked.Reps && s.LoadKg == linked.LoadKg && !s.Failed) is { } set)
            {
                marked.Add(set.Id);
            }
        }

        return marked;
    }

    private static IEnumerable<StrengthSet> Sets(Session session) =>
        session.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Where(s => !s.IsWarmup && !s.Failed);

    private static IEnumerable<StrengthSet> Heaviest(IEnumerable<StrengthSet> sets) =>
        sets.Where(s => RepMaxRecord.RepChoices.Contains(s.Reps) && s.LoadKg > 0)
            .GroupBy(s => (s.MovementId, s.Reps))
            .Select(g => g.OrderByDescending(s => s.LoadKg).ThenBy(s => s.Position).First());
}
