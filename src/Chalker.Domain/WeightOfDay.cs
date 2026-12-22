namespace Chalker.Domain;

/// <summary>
/// The athlete's weight on a day, beside the records (#890, ADR 0059): the mean of the weigh-ins of the 7 days ending
/// on that day. Each day's weigh-ins are averaged first, then the days, so that a day weighed three times counts once.
/// Typed and received weights count alike; a deleted weigh-in does not count. The days are those of the weigh-ins,
/// already in the athlete's zone (a typed weight is dated by the athlete, a received one on the scale's clock). It is
/// derived on each view and never stored.
/// </summary>
public sealed class WeightOfDay
{
    /// <summary>The days of the window, the day itself included.</summary>
    public const int Days = 7;

    private readonly SortedDictionary<DateOnly, decimal> _daily;

    private WeightOfDay(SortedDictionary<DateOnly, decimal> daily) => _daily = daily;

    /// <summary>No weigh-in at all: no day has a weight.</summary>
    public bool IsEmpty => _daily.Count == 0;

    public static WeightOfDay Of(IEnumerable<BodyWeight> weights) =>
        new(new SortedDictionary<DateOnly, decimal>(weights
            .Where(w => w.WeightKg is not null)
            .GroupBy(w => w.MeasuredOn)
            .ToDictionary(g => g.Key, g => g.Average(w => w.WeightKg!.Value))));

    /// <summary>The weight of <paramref name="day"/>; null when no weigh-in falls in its window.</summary>
    public decimal? On(DateOnly day)
    {
        var from = day.AddDays(-(Days - 1));
        var window = _daily.Where(d => d.Key >= from && d.Key <= day).Select(d => d.Value).ToList();
        return window.Count == 0 ? null : window.Average();
    }

    /// <summary>The weight of every day from <paramref name="from"/> to <paramref name="to"/> that has one, in order.</summary>
    public IReadOnlyList<(DateOnly Day, decimal Kg)> Curve(DateOnly from, DateOnly to)
    {
        var curve = new List<(DateOnly, decimal)>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (On(day) is { } kg)
            {
                curve.Add((day, kg));
            }
        }

        return curve;
    }

    /// <summary>The first day with a weigh-in; null without any.</summary>
    public DateOnly? First => IsEmpty ? null : _daily.Keys.First();

    /// <summary>The load as a multiple of the weight, to two decimals: « 1,75 × ton poids ».</summary>
    public static decimal Ratio(decimal loadKg, decimal weightKg) => Math.Round(loadKg / weightKg, 2, MidpointRounding.AwayFromZero);

    /// <summary>The ratio of a record: null when its day has no weight.</summary>
    public decimal? RatioOf(RepMaxRecord record) => On(record.PerformedOn) is { } weight ? Ratio(record.LoadKg, weight) : null;
}
