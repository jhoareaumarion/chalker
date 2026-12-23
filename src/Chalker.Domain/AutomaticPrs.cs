namespace Chalker.Domain;

/// <summary>
/// A Force set, or a Renfo set of a lift (#873, ADR 0060), heavier than the athlete's PR becomes a record by itself
/// (#545, ADR 0045): which sets, which records a save removes, which sets of older sessions are offered, and which
/// set of a session is marked as the PR. A line of an AMRAP, a For Time or an EMOM never does: it may have been split.
/// </summary>
public static class AutomaticPrs
{
    /// <summary>What saving a done session does to its records.</summary>
    public sealed record Outcome(IReadOnlyList<RepMaxRecord> Removed, IReadOnlyList<RepMaxRecord> Added);

    /// <summary>
    /// A set that can become a record: a Force set, or a Renfo set of a lift. <see cref="Id"/> is that of the
    /// <see cref="StrengthSet"/> or <see cref="PartMovement"/>; <see cref="Order"/> puts the sets of a session in the order of its parts.
    /// </summary>
    public sealed record CountedSet(Guid Id, Guid MovementId, int Reps, decimal LoadKg, int Order, bool PrDeclined, Action Decline);

    /// <summary>A set of an older session that would have been recorded: <see cref="PrAtDate"/> is the PR it beats, null for a first record.</summary>
    public sealed record Offer(Session Session, SessionPart Part, CountedSet Set, decimal? PrAtDate);

    /// <summary>
    /// The records a done session saved again keeps in step: a record linked to the session goes when no Force set,
    /// done and not a warm-up, has its lift and reps with at least its load; then, for each lift and rep count of 1, 3
    /// or 5, the heaviest such set strictly heavier than the PR on the session's date becomes a record, linked to it.
    /// <paramref name="records"/> holds the athlete's records of the lifts concerned and those linked to the session.
    /// <paramref name="lifts"/> are the ids of the lifts, to count the sets of a Renfo; without it only Force sets count.
    /// </summary>
    public static Outcome Apply(Session session, IReadOnlyCollection<RepMaxRecord> records, DateTimeOffset now, IReadOnlySet<Guid>? lifts = null)
    {
        if (session.IsPlanned)
        {
            return new([], []);
        }

        var sets = Sets(session, lifts).ToList();
        var removed = records
            .Where(r => r.SessionId == session.Id && !sets.Any(c => c.Set.MovementId == r.MovementId && c.Set.Reps == r.Reps && c.Set.LoadKg >= r.LoadKg))
            .ToList();
        var kept = records.Except(removed).ToList();
        var added = new List<RepMaxRecord>();
        foreach (var (_, heaviest) in Heaviest(sets))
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
    public static IReadOnlyList<Offer> Offers(IEnumerable<Session> sessions, IReadOnlyCollection<RepMaxRecord> records, IReadOnlySet<Guid>? lifts = null) =>
    [
        .. sessions.Where(s => !s.IsPlanned).OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt)
            .SelectMany(session => OffersOf(session, records, lifts)),
    ];

    /// <summary>The offers of one session.</summary>
    public static IEnumerable<Offer> OffersOf(Session session, IReadOnlyCollection<RepMaxRecord> records, IReadOnlySet<Guid>? lifts = null)
    {
        if (session.IsPlanned)
        {
            yield break;
        }

        foreach (var (part, set) in Heaviest(Sets(session, lifts)).Where(c => !c.Set.PrDeclined))
        {
            var pr = PrRules.CurrentPr(records.Where(r => r.MovementId == set.MovementId && r.Reps == set.Reps && r.PerformedOn <= session.PerformedOn));
            if (pr is null || set.LoadKg > pr.LoadKg)
            {
                yield return new(session, part, set, pr?.LoadKg);
            }
        }
    }

    /// <summary>
    /// The record a set becomes, linked to its session; null when its load is not a valid record. Only a record saved
    /// with the session is <paramref name="celebrate"/>d by the notification of 19:00 (#567); one added from an offer is not.
    /// </summary>
    public static RepMaxRecord? Create(Session session, CountedSet set, DateTimeOffset now, bool celebrate = false)
    {
        var load = set.LoadKg.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var (value, _) = RepMaxInput.Validate(set.Reps, load, session.PerformedOn, null, session.PerformedOn);
        return value is null ? null : RepMaxRecord.Create(set.MovementId, value, now, session.Id, celebrate);
    }

    /// <summary>
    /// The sets of the session to mark « PR » (#545): for each record linked to the session that is the current PR of
    /// its lift and rep count among <paramref name="records"/>, the first set, in position order, of that lift, reps and load; none when the record was corrected since.
    /// </summary>
    public static IReadOnlySet<Guid> Marked(Session session, IReadOnlyCollection<RepMaxRecord> records, IReadOnlySet<Guid>? lifts = null)
    {
        var marked = new HashSet<Guid>();
        var sets = Sets(session, lifts).OrderBy(c => c.Set.Order).ToList();
        foreach (var linked in records.Where(r => r.SessionId == session.Id))
        {
            var current = PrRules.CurrentPr(records.Where(r => r.MovementId == linked.MovementId && r.Reps == linked.Reps));
            if (current?.Id == linked.Id && sets.FirstOrDefault(c => c.Set.MovementId == linked.MovementId && c.Set.Reps == linked.Reps && c.Set.LoadKg == linked.LoadKg).Set is { } set)
            {
                marked.Add(set.Id);
            }
        }

        return marked;
    }

    /// <summary>
    /// The sets that can become a record, in the order of the session: the Force sets that are not warm-ups or failed,
    /// and, with <paramref name="lifts"/>, the sets of a lift in a Renfo with reps and a load that is not a pair of bells, not a warm-up;
    /// with <paramref name="withWods"/> also those of an AMRAP, a For Time and an EMOM, which only feed the PRs to attempt (#874).
    /// </summary>
    internal static IEnumerable<(SessionPart Part, CountedSet Set)> Sets(Session session, IReadOnlySet<Guid>? lifts, bool withWods = false)
    {
        foreach (var part in session.Parts)
        {
            if (part is StrengthPart strength)
            {
                foreach (var set in strength.Sets.Where(s => !s.IsWarmup && !s.Failed))
                {
                    yield return (part, new(set.Id, set.MovementId, set.Reps, set.LoadKg, part.Position * 1000 + set.Position, set.PrDeclined, set.DeclinePr));
                }
            }
            else if (lifts is not null && (part is AccessoryPart || (withWods && part is AmrapPart or ForTimePart or EmomPart)))
            {
                foreach (var line in part.Movements.Where(m => !m.IsWarmup && m.Reps is not null && lifts.Contains(m.MovementId)))
                {
                    if (line.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg && !q.Pair) is { } load)
                    {
                        yield return (part, new(line.Id, line.MovementId, line.Reps!.Value, load.Value, part.Position * 1000 + line.Position * 20 + line.SetPosition, line.PrDeclined, line.DeclinePr));
                    }
                }
            }
        }
    }

    private static IEnumerable<(SessionPart Part, CountedSet Set)> Heaviest(IEnumerable<(SessionPart Part, CountedSet Set)> sets) =>
        sets.Where(c => RepMaxRecord.RepChoices.Contains(c.Set.Reps) && c.Set.LoadKg > 0)
            .GroupBy(c => (c.Set.MovementId, c.Set.Reps))
            .Select(g => g.OrderByDescending(c => c.Set.LoadKg).ThenBy(c => c.Set.Order).First());
}
