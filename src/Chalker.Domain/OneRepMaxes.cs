namespace Chalker.Domain;

/// <summary>Where a 1RM comes from (ADR 0020 rule 2).</summary>
public enum OneRepMaxSource
{
    Recorded,
    FromThreeRepMax,
    FromFiveRepMax,
}

/// <summary>
/// A 1RM, recorded or estimated (ADR 0020). <see cref="Record"/> is the rep-max record the value comes from (its
/// lift, date and load). <see cref="Converted"/> is true when that record is of a related lift (rule 3).
/// <see cref="LoadKg"/> is not rounded: views round it to 0.5 kg.
/// </summary>
public sealed record OneRepMax(decimal LoadKg, OneRepMaxSource Source, RepMaxRecord Record, bool Converted);

/// <summary>The only estimate of a 1RM (ADR 0020): every view that shows or uses one calls it. Nothing is stored.</summary>
public static class OneRepMaxes
{
    /// <summary>The rep counts whose PR gives a 1RM, in the order of preference: a 3RM or a 5RM by Epley, load × (30 + reps) / 30.</summary>
    private static readonly (int Reps, OneRepMaxSource Source)[] Sources =
    [
        (1, OneRepMaxSource.Recorded),
        (3, OneRepMaxSource.FromThreeRepMax),
        (5, OneRepMaxSource.FromFiveRepMax),
    ];

    /// <param name="liftId">The lift whose 1RM is wanted.</param>
    /// <param name="records">One athlete's records, any lifts and rep counts.</param>
    /// <param name="ratios">
    /// By movement id, the ratios of the lift and its related lifts (<see cref="MovementCatalogue.RatiosFor"/>);
    /// empty for a lift without one.
    /// </param>
    /// <param name="asOf">Only records performed on or before this date count: a session passes its own.</param>
    /// <returns>Null when no record applies.</returns>
    public static OneRepMax? Of(Guid liftId, IEnumerable<RepMaxRecord> records, IReadOnlyDictionary<Guid, decimal> ratios, DateOnly asOf)
    {
        var byLift = records.Where(r => r.PerformedOn <= asOf).ToLookup(r => r.MovementId);
        if (Own(byLift[liftId]) is { } own)
        {
            return own;
        }

        if (!ratios.TryGetValue(liftId, out var target))
        {
            return null;
        }

        // Converted once, from records only: the most recent source, then the higher ratio.
        return ratios.Where(r => r.Key != liftId)
            .Select(r => (Ratio: r.Value, Max: Own(byLift[r.Key])))
            .Where(c => c.Max is not null)
            .OrderByDescending(c => c.Max!.Record.PerformedOn)
            .ThenByDescending(c => c.Ratio)
            .ThenByDescending(c => c.Max!.LoadKg)
            .Select(c => c.Max! with { LoadKg = c.Max.LoadKg * target / c.Ratio, Converted = true })
            .FirstOrDefault();
    }

    private static OneRepMax? Own(IEnumerable<RepMaxRecord> records)
    {
        foreach (var (reps, source) in Sources)
        {
            if (PrRules.CurrentPr(records.Where(r => r.Reps == reps)) is { } pr)
            {
                return new OneRepMax(reps == 1 ? pr.LoadKg : pr.LoadKg * (30 + reps) / 30, source, pr, Converted: false);
            }
        }

        return null;
    }
}

/// <summary>How suitable a set's load is for its reps, against the 1RM (ADR 0021).</summary>
public enum EffortZone
{
    /// <summary>Two reps or more left in reserve: green.</summary>
    InReserve,

    /// <summary>From one rep beyond the predicted maximum up to one rep in reserve: yellow.</summary>
    NearMax,

    /// <summary>Two reps or more beyond the predicted maximum, or a load above the 1RM: red.</summary>
    BeyondMax,
}

/// <summary>How hard a set was against a 1RM (ADR 0020 rule 4, ADR 0021).</summary>
public static class SetEffort
{
    /// <summary>
    /// What a set counts in the muscle load (ADR 0020), from its reps in reserve: 1 with 0 to 4 or when unknown,
    /// 0.5 with 5 to 10, else 0.25.
    /// </summary>
    public static decimal Factor(int? repsInReserve) => repsInReserve switch
    {
        null or <= 4 => 1m,
        <= 10 => 0.5m,
        _ => 0.25m,
    };

    /// <returns>100 × load / 1RM, not rounded; null without a load.</returns>
    public static decimal? PercentOfMax(decimal loadKg, OneRepMax max) => PercentOfMax(loadKg, max.LoadKg);

    /// <returns>100 × load / max, not rounded; null without a load. For a max that is not a record: an estimate or a base.</returns>
    public static decimal? PercentOfMax(decimal loadKg, decimal maxKg) => loadKg > 0 ? 100 * loadKg / maxKg : null;

    /// <summary>
    /// The reps that were left: those possible at this load, 30 × (max / load − 1) (Epley, inverted), rounded, at
    /// least 1 when the load is not above the max and 0 above it, minus the reps done; never below 0.
    /// </summary>
    /// <returns>Null without a load.</returns>
    public static int? RepsInReserve(int reps, decimal loadKg, OneRepMax max) =>
        loadKg > 0 ? Math.Max(0, PossibleReps(loadKg, max) - reps) : null;

    /// <summary>
    /// The zone of the set (ADR 0021), from its margin: the possible reps of <see cref="RepsInReserve"/> minus the
    /// reps done, not floored. Green at 2 or more, red at −2 or less or above the max, yellow between.
    /// </summary>
    /// <returns>Null without a load.</returns>
    public static EffortZone? Zone(int reps, decimal loadKg, OneRepMax max) => Zone(reps, loadKg, max.LoadKg);

    /// <summary>The zone against a max in kg that is not a record: an estimate or a base.</summary>
    public static EffortZone? Zone(int reps, decimal loadKg, decimal maxKg)
    {
        if (loadKg <= 0)
        {
            return null;
        }

        var margin = (long)PossibleReps(loadKg, maxKg) - reps;
        return loadKg > maxKg || margin <= -2 ? EffortZone.BeyondMax
            : margin >= 2 ? EffortZone.InReserve
            : EffortZone.NearMax;
    }

    private static int PossibleReps(decimal loadKg, OneRepMax max) => PossibleReps(loadKg, max.LoadKg);

    private static int PossibleReps(decimal loadKg, decimal maxKg) => loadKg > maxKg
        ? 0
        : Math.Max(1, (int)Math.Min(int.MaxValue, Math.Round(30 * (maxKg - loadKg) / loadKg, MidpointRounding.AwayFromZero)));
}
