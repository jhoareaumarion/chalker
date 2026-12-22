namespace Chalker.Domain;

/// <summary>
/// What a PR session says of the athlete's weight on a lift (#891, ADR 0059): the weight of the PR's day and today's,
/// when they differ by 2 % or more of the former, and the best ratio of that lift and rep count in kilos at today's
/// weight. Information only: it changes no load and no target.
/// </summary>
/// <param name="PrKg">The weight of the PR's day.</param>
/// <param name="TodayKg">Today's weight.</param>
/// <param name="Best">The record with the best ratio; the heaviest, then the latest, of equal ones.</param>
/// <param name="BestRatio">Its ratio.</param>
/// <param name="BestAtTodayKg">Today's weight times the best ratio, rounded to 0.5 kg.</param>
public sealed record WeightSincePr(decimal PrKg, decimal TodayKg, RepMaxRecord Best, decimal BestRatio, decimal BestAtTodayKg)
{
    /// <summary>The change of weight that is said, as a share of the weight at the PR: above the noise of a 7-day mean.</summary>
    public const decimal Threshold = 0.02m;

    /// <summary>
    /// Null when the PR's day or today has no weight, or when the two are closer than the threshold.
    /// <paramref name="records"/> are those of the PR's lift and rep count.
    /// </summary>
    public static WeightSincePr? Of(WeightOfDay weights, RepMaxRecord pr, IEnumerable<RepMaxRecord> records, DateOnly today)
    {
        if (weights.On(pr.PerformedOn) is not { } then || weights.On(today) is not { } now || Math.Abs(now - then) < then * Threshold)
        {
            return null;
        }

        // The PR's day has a weight, so at least one record has a ratio.
        var (best, ratio) = records
            .Where(r => r.PerformedOn <= today)
            .Append(pr)
            .Select(r => (Record: r, Ratio: weights.RatioOf(r)))
            .Where(x => x.Ratio is not null)
            .OrderByDescending(x => x.Ratio).ThenByDescending(x => x.Record.LoadKg).ThenByDescending(x => x.Record.PerformedOn)
            .Select(x => (x.Record, x.Ratio!.Value))
            .First();
        return new(then, now, best, ratio, Math.Round(now * ratio * 2, MidpointRounding.AwayFromZero) / 2);
    }
}
