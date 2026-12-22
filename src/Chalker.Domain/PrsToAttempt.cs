namespace Chalker.Domain;

/// <summary>Where the set a PR to attempt comes from was done.</summary>
public enum PrSourcePart
{
    Amrap,
    ForTime,
    Emom,
    Renfo,
    Force,
}

/// <summary>
/// The set an estimate comes from: <see cref="Reps"/> is the reps it was counted at (a WOD set at 5 at most, ADR 0060),
/// <see cref="SessionId"/> the session it was done in.
/// </summary>
public sealed record PrSourceSet(Guid SessionId, PrSourcePart Part, int Reps, decimal LoadKg, DateOnly On);

/// <summary>A PR worth attempting at one rep count: the current <see cref="PrKg"/>, the <see cref="EstimateKg"/> and its <see cref="Source"/>.</summary>
public sealed record PrToAttempt(int Reps, decimal PrKg, decimal EstimateKg, PrSourceSet Source)
{
    /// <summary>The expected gain, the estimate over the PR minus 1 (ADR 0064): 0.05 for +5 %.</summary>
    public decimal Gain => EstimateKg / PrKg - 1;
}

/// <summary>The PRs to attempt of one lift, by rep count (1, 3, 5).</summary>
public sealed record LiftPrsToAttempt(Guid LiftId, IReadOnlyList<PrToAttempt> Attempts)
{
    /// <summary>
    /// The rep count most worth a session (ADR 0064): the largest expected gain, the newest set on a tie, then the
    /// lowest rep count. It orders the lifts.
    /// </summary>
    public PrToAttempt Best => Attempts.OrderByDescending(a => a.Gain).ThenByDescending(a => a.Source.On).ThenBy(a => a.Reps).First();
}

/// <summary>
/// The PRs worth attempting (#874, ADR 0060 rule 2): a lift and a rep count where the athlete has a record and where
/// the sets of the last 12 weeks let them expect a higher one. Derived on each view from the done sessions, never stored.
/// The tile « Force » of the home page (#1006), the PR board and the lift page call the same function.
/// </summary>
public static class PrsToAttempt
{
    /// <summary>The sets read are those of the last 12 weeks (a convention, ADR 0060).</summary>
    public const int WeeksRead = 12;

    /// <summary>A WOD set may have been split: it counts as this many reps at most (ADR 0060).</summary>
    public const int WodMaxReps = 5;

    /// <summary>A Renfo or Force set counts up to this many reps; Epley is not used above (ADR 0060).</summary>
    public const int MaxReps = 10;

    /// <summary>A drop lift gets a 1RM only, from sets of this many reps or fewer (ADR 0060).</summary>
    public const int DropMaxReps = 3;

    /// <summary>The estimate is rounded down to this step and must beat the PR by at least one (ADR 0060), in kg.</summary>
    public const decimal Step = 2.5m;

    /// <summary>
    /// The lifts with a PR to attempt, the largest expected gain in % first and the newest set on a tie (ADR 0064,
    /// replacing the newest set first of ADR 0060), each with its rep counts in order. <paramref name="lifts"/> holds the lifts concerned, by id, with whether each is a drop lift (ADR 0045).
    /// <paramref name="dismissed"/> holds the estimate stored when the athlete ignored a lift and rep count: it stays
    /// hidden until an estimate is higher. <paramref name="today"/> is the athlete's day (ADR 0043).
    /// </summary>
    public static IReadOnlyList<LiftPrsToAttempt> Of(
        IEnumerable<Session> sessions,
        IReadOnlyCollection<RepMaxRecord> records,
        IReadOnlyDictionary<Guid, bool> lifts,
        DateOnly today,
        IReadOnlyDictionary<(Guid LiftId, int Reps), decimal>? dismissed = null)
    {
        var liftIds = lifts.Keys.ToHashSet();
        var oldest = today.AddDays(-WeeksRead * 7);
        var best = new Dictionary<(Guid LiftId, int Reps), (decimal Estimate, PrSourceSet Source)>();
        foreach (var session in sessions.Where(s => !s.IsPlanned && s.PerformedOn >= oldest && s.PerformedOn <= today)
                     .OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt))
        {
            foreach (var (part, set) in AutomaticPrs.Sets(session, liftIds, withWods: true))
            {
                var wod = part is AmrapPart or ForTimePart or EmomPart;
                var reps = wod ? Math.Min(set.Reps, WodMaxReps) : set.Reps;
                if (reps is < 1 or > MaxReps || set.LoadKg <= 0)
                {
                    continue;
                }

                // A Force set of a lift with no record, or outside the lifts asked for, has no PR to attempt.
                if (!lifts.TryGetValue(set.MovementId, out var drop))
                {
                    continue;
                }

                var epley = set.LoadKg * (1 + reps / 30m);
                var source = new PrSourceSet(session.Id, Kind(part), reps, set.LoadKg, session.PerformedOn);
                foreach (var n in RepMaxRecord.RepChoices)
                {
                    if (drop && (n != 1 || reps > DropMaxReps))
                    {
                        continue;
                    }

                    var estimate = Math.Floor(epley / (n == 1 ? 1 : 1 + n / 30m) / Step) * Step;
                    var key = (set.MovementId, n);
                    // Sessions come oldest first: an equal estimate from a later set takes the place.
                    if (!best.TryGetValue(key, out var held) || estimate >= held.Estimate)
                    {
                        best[key] = (estimate, source);
                    }
                }
            }
        }

        var attempts = new List<(Guid LiftId, PrToAttempt Attempt)>();
        foreach (var ((liftId, reps), (estimate, source)) in best)
        {
            var pr = PrRules.CurrentPr(records.Where(r => r.MovementId == liftId && r.Reps == reps));
            if (pr is null || estimate < pr.LoadKg + Step)
            {
                continue;
            }

            if (dismissed is not null && dismissed.TryGetValue((liftId, reps), out var ignored) && estimate <= ignored)
            {
                continue;
            }

            attempts.Add((liftId, new PrToAttempt(reps, pr.LoadKg, estimate, source)));
        }

        return [.. attempts.GroupBy(a => a.LiftId)
            .Select(g => new LiftPrsToAttempt(g.Key, [.. g.Select(a => a.Attempt).OrderBy(a => a.Reps)]))
            .OrderByDescending(l => l.Best.Gain).ThenByDescending(l => l.Best.Source.On).ThenBy(l => l.LiftId)];
    }

    private static PrSourcePart Kind(SessionPart part) => part switch
    {
        AmrapPart => PrSourcePart.Amrap,
        ForTimePart => PrSourcePart.ForTime,
        EmomPart => PrSourcePart.Emom,
        AccessoryPart => PrSourcePart.Renfo,
        _ => PrSourcePart.Force,
    };
}
