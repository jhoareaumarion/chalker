namespace Chalker.Domain;

/// <summary>What the athlete is told when a record is saved (#28, ADR 0007).</summary>
public abstract record EntryOutcome
{
    private EntryOutcome()
    {
    }

    /// <summary>Strictly heavier than every other record. <see cref="Previous"/> is the former current PR; null for a first record.</summary>
    public sealed record NewPr(RepMaxRecord? Previous) : EntryOutcome;

    /// <summary>Equal to the heaviest other record. <see cref="Current"/> is the current PR: the earlier of the equal records.</summary>
    public sealed record EqualsCurrentPr(RepMaxRecord Current) : EntryOutcome;

    /// <summary>Lighter than the heaviest. <see cref="WasPrAtItsDate"/>: a backdated record that is a past PR.</summary>
    public sealed record NotPr(RepMaxRecord Current, bool WasPrAtItsDate) : EntryOutcome;
}

/// <summary>
/// PR status, derived from an athlete's records for one lift and one rep count (ADR 0007). Every function
/// expects records of a single lift and rep count.
/// </summary>
public static class PrRules
{
    /// <summary>Display order: load, heaviest first; then date, earliest first; then creation, earliest first.</summary>
    public static IReadOnlyList<RepMaxRecord> DisplayOrder(IEnumerable<RepMaxRecord> records) =>
        [.. records.OrderByDescending(r => r.LoadKg).ThenBy(r => r.PerformedOn).ThenBy(r => r.CreatedAt)];

    /// <summary>The first record in display order; null when there is none.</summary>
    public static RepMaxRecord? CurrentPr(IEnumerable<RepMaxRecord> records)
    {
        var ordered = DisplayOrder(records);
        return ordered.Count > 0 ? ordered[0] : null;
    }

    /// <summary>
    /// The records that were a PR at their date (strictly heavier than every record before them in time order),
    /// each with its gain over the preceding one; the first has no gain.
    /// </summary>
    public static IReadOnlyDictionary<Guid, decimal?> PrsAtTheirDate(IEnumerable<RepMaxRecord> records)
    {
        var prs = new Dictionary<Guid, decimal?>();
        decimal? best = null;
        foreach (var record in records.OrderBy(r => r.PerformedOn).ThenBy(r => r.CreatedAt))
        {
            if (best is null || record.LoadKg > best)
            {
                prs[record.Id] = record.LoadKg - best;
                best = record.LoadKg;
            }
        }

        return prs;
    }

    /// <summary>
    /// The message for <paramref name="entered"/>, which depends only on the loads of the other records,
    /// whatever their dates. <paramref name="records"/> holds every record of the lift and rep count, the entered one included.
    /// </summary>
    public static EntryOutcome OnEntry(RepMaxRecord entered, IReadOnlyCollection<RepMaxRecord> records)
    {
        var previous = CurrentPr(records.Where(r => r.Id != entered.Id));
        if (previous is null || entered.LoadKg > previous.LoadKg)
        {
            return new EntryOutcome.NewPr(previous);
        }

        var current = CurrentPr(records)!;
        return entered.LoadKg == previous.LoadKg
            ? new EntryOutcome.EqualsCurrentPr(current)
            : new EntryOutcome.NotPr(current, PrsAtTheirDate(records).ContainsKey(entered.Id));
    }
}
