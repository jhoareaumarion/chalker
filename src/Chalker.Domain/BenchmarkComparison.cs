namespace Chalker.Domain;

/// <summary>Which of two results is the one that was capped, when a For Time finished is set against one that was not.</summary>
public enum CappedSide
{
    None,
    This,
    Other,

    /// <summary>Both, one counted in reps missing and the other in reps done, as before ADR 0053: neither is better.</summary>
    Unlike,
}

/// <summary>What a <see cref="BenchmarkComparison.Difference"/> counts in.</summary>
public enum DifferenceUnit
{
    Seconds,
    Reps,

    /// <summary>The reps missing at the cap (#749): fewer is better.</summary>
    RepsMissing,
}

/// <summary>
/// The comparison of an attempt of a benchmark with the athlete's others of the same version (ADR 0047), a pure function
/// of those attempts and derived on each view, never stored. Only the athlete's own attempts are given to it (ADR 0005).
/// An attempt is seen as of its date: a later attempt changes nothing of what an earlier one shows (ADR 0020, rule 1).
/// </summary>
public static class BenchmarkComparison
{
    /// <summary>
    /// A difference under this share of the other result's figure, in per cent, is within normal variation (the SEM of
    /// Fight Gone Bad, decided by the owner on 2026-12-17).
    /// </summary>
    public const int NormalVariationPercent = 6;

    /// <summary>One saved attempt of a benchmark version: a scored part marked with it, on its session's date and time.</summary>
    public sealed record Attempt(DateOnly On, TimeOnly At, SessionPart Part)
    {
        public string Key => Part.BenchmarkKey!;

        public BenchmarkLevel Level => Part.BenchmarkVersion!.Value;

        public short Position => Part.Position;

        /// <summary>The order attempts happened in: session date, then time, then position of the part in the session.</summary>
        internal (DateOnly, TimeOnly, short) When => (On, At, Position);
    }

    /// <summary>
    /// This attempt against another one, in the part's unit and in per cent of the OTHER attempt's figure. <see cref="Sign"/>
    /// is 1 when this attempt is better, 0 when equal, -1 when worse. <see cref="Amount"/> is this figure minus the other, null
    /// when there is none to tell (a finished For Time against a capped one, or two capped ones not counted alike: <see cref="Capped"/> says which).
    /// <see cref="Percent"/> is null when the other figure is 0. <see cref="Normal"/>: under
    /// <see cref="NormalVariationPercent"/> of the other figure.
    /// </summary>
    public sealed record Difference(int Sign, int? Amount, decimal? Percent, DifferenceUnit Unit, CappedSide Capped, bool Normal);

    /// <summary>
    /// What to say of an attempt. <see cref="Previous"/> is the latest earlier attempt of its version. <see cref="Best"/> is
    /// the best of the earlier ones, the earliest on equal results: when <see cref="IsNewBest"/> it is the best before this
    /// attempt, else the best so far, which this attempt does not beat. Both are null for a first attempt, and so are the
    /// differences.
    /// </summary>
    public sealed record Result(Attempt Attempt, Attempt? Previous, Attempt? Best, bool IsNewBest, Difference? VsPrevious, Difference? VsBest)
    {
        public bool IsFirst => Previous is null;
    }

    /// <summary>The comparison of <paramref name="attempt"/> with those of <paramref name="attempts"/> of its benchmark version that came before it.</summary>
    public static Result Of(Attempt attempt, IEnumerable<Attempt> attempts)
    {
        var earlier = Ordered(attempts.Where(a => a.Key == attempt.Key && a.Level == attempt.Level && a.When.CompareTo(attempt.When) < 0));
        var previous = earlier.LastOrDefault();
        var best = Best(earlier);
        var isNewBest = best is not null && Compare(attempt.Part, best.Part).Sign > 0;
        return new(attempt, previous, best, isNewBest, previous is null ? null : Compare(attempt.Part, previous.Part), best is null ? null : Compare(attempt.Part, best.Part));
    }

    /// <summary>
    /// The best of <paramref name="attempts"/>, which are of one benchmark version; the earliest on equal results. Null for
    /// none. A For Time capped in reps done (ADR 0053) is the best only when there is no other kind of result: it has no
    /// order with one in reps missing, and loses to a time.
    /// </summary>
    public static Attempt? Best(IEnumerable<Attempt> attempts)
    {
        var ranked = Ordered(attempts);
        if (ranked.Any(a => a.Part is not ForTimePart { RepsAtCap: not null }))
        {
            ranked.RemoveAll(a => a.Part is ForTimePart { RepsAtCap: not null });
        }

        Attempt? best = null;
        foreach (var attempt in ranked)
        {
            if (best is null || Compare(attempt.Part, best.Part).Sign > 0)
            {
                best = attempt;
            }
        }

        return best;
    }

    /// <summary>
    /// The attempts that are the best of their benchmark version, among <paramref name="attempts"/> of one benchmark: one
    /// per version, by identifier of the part.
    /// </summary>
    public static IReadOnlySet<Guid> BestOfEachVersion(IEnumerable<Attempt> attempts) =>
        attempts.GroupBy(a => a.Level).Select(g => Best(g)!.Part.Id).ToHashSet();

    private static List<Attempt> Ordered(IEnumerable<Attempt> attempts) => [.. attempts.OrderBy(a => a.When)];

    /// <summary>This result against another of the same type, as the type orders them; null parts of another type are equal.</summary>
    public static Difference Compare(SessionPart result, SessionPart other)
    {
        switch (result, other)
        {
            case (ForTimePart { TimeSeconds: { } time }, ForTimePart { TimeSeconds: { } otherTime }):
                return Figure(otherTime.CompareTo(time), time, otherTime, DifferenceUnit.Seconds);
            case (ForTimePart { TimeSeconds: { } }, ForTimePart):
                return new(1, null, null, DifferenceUnit.Seconds, CappedSide.Other, false);
            case (ForTimePart, ForTimePart { TimeSeconds: { } }):
                return new(-1, null, null, DifferenceUnit.Seconds, CappedSide.This, false);
            case (ForTimePart { RepsMissing: { } missing }, ForTimePart { RepsMissing: { } otherMissing }):
                return Figure(otherMissing.CompareTo(missing), missing, otherMissing, DifferenceUnit.RepsMissing);
            case (ForTimePart { RepsMissing: not null }, ForTimePart { RepsAtCap: not null }) or (ForTimePart { RepsAtCap: not null }, ForTimePart { RepsMissing: not null }):
                return new(0, null, null, DifferenceUnit.Reps, CappedSide.Unlike, false);
            case (ForTimePart forTime, ForTimePart otherForTime):
                return Figure((forTime.RepsAtCap ?? 0).CompareTo(otherForTime.RepsAtCap ?? 0), forTime.RepsAtCap ?? 0, otherForTime.RepsAtCap ?? 0, DifferenceUnit.Reps);
            case (AmrapPart amrap, AmrapPart otherAmrap):
                // A part without a score (a plan, ADR 0049) counts as 0 rounds and 0 reps.
                var (total, otherTotal) = (TotalReps(amrap), TotalReps(otherAmrap));
                var counted = RoundReps(amrap) > 0 && RoundReps(otherAmrap) > 0;
                // A score given as a number of reps has 0 rounds (ADR 0053): 130 reps is not less than 1 round.
                var order = counted && (amrap.Rounds is 0 || otherAmrap.Rounds is 0) ? total.CompareTo(otherTotal)
                    : amrap.Rounds != otherAmrap.Rounds ? (amrap.Rounds ?? 0).CompareTo(otherAmrap.Rounds ?? 0)
                    : (amrap.ExtraReps ?? 0).CompareTo(otherAmrap.ExtraReps ?? 0);
                // Without a round of counted reps there are no total reps to tell the difference in.
                var figure = Figure(order, total, otherTotal, DifferenceUnit.Reps);
                return counted ? figure : figure with { Amount = null, Percent = null, Normal = false };
            case (EmomPart emom, EmomPart otherEmom):
                return Figure((emom.TotalReps ?? 0).CompareTo(otherEmom.TotalReps ?? 0), emom.TotalReps ?? 0, otherEmom.TotalReps ?? 0, DifferenceUnit.Reps);
            default:
                return new(0, null, null, DifferenceUnit.Reps, CappedSide.None, false);
        }
    }

    private static Difference Figure(int order, int figure, int other, DifferenceUnit unit)
    {
        var amount = figure - other;
        var percent = other == 0 ? (decimal?)null : amount * 100m / other;
        // Exact in integers: |amount| / other < 6 / 100.
        var normal = other != 0 && Math.Abs((long)amount) * 100 < (long)NormalVariationPercent * other;
        return new(Math.Sign(order), amount, percent, unit, CappedSide.None, normal);
    }

    /// <summary>
    /// What an AMRAP counts in one round, from the attempt's own lines as <see cref="PartMovement.Count"/> counts them (#520,
    /// #521), so a modified round counts as it was done. A buy-in is not in a round (#750).
    /// </summary>
    public static int RoundReps(AmrapPart amrap) => amrap.Movements.Where(m => !m.IsBuyIn).Sum(m => PartMovement.Count(m.Reps, m.Quantities.Select(q => (q.Unit, q.Value))));

    /// <summary>The reps of an AMRAP: rounds × the reps of one round + the extra reps; 0 without a score.</summary>
    public static int TotalReps(AmrapPart amrap) => ((amrap.Rounds ?? 0) * RoundReps(amrap)) + (amrap.ExtraReps ?? 0);
}
