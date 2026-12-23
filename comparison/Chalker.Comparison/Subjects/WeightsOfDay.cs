using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The weight of a day beside the records, and since a PR (ADR 0059): <see cref="WeightOfDay"/> and <see cref="WeightSincePr"/>.</summary>
internal sealed class WeightsOfDay : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.FromHours(1));

    private static readonly Movement Squat = MadeUp.Lift("Back squat");

    protected override IEnumerable<Case> Cases()
    {
        var pr = Record(140, 100);
        yield return Of("No weigh-in", pr, []);
        yield return Of("Only a deleted weigh-in", pr, [Deleted(90, 1)]);
        yield return Of("A window of 7 days, given in any order", pr, [Typed(80, 6), Typed(79, 7), Typed(81.5m, 0), Typed(82, -1)]);
        yield return Of("Each day is averaged first, a deleted weigh-in left out", pr, [Received(80, 0), Received(81, 0), Typed(82, 0), Typed(84, 2), Deleted(200, 0)]);
        yield return Of("A mean that does not end", pr, [Typed(80, 100), Received(74.52m, 0), Received(74.61m, 0), Received(74.6m, 0), Typed(75, 1), Received(75.1m, 3)]);

        // From 2 % of the weight at the PR, above or below.
        foreach (var today in new[] { 78.4m, 78.41m, 80m, 81.59m, 81.6m })
        {
            yield return Of($"80 kg at the PR, {today.ToString(System.Globalization.CultureInfo.InvariantCulture)} today", pr, [Typed(80, 100), Typed(today, 0)], pr);
        }

        yield return Of("No weight on the day of the PR", pr, [Typed(70, 0)], pr);
        yield return Of("No weight today", pr, [Typed(80, 100), Typed(70, 7)], pr);

        // 1.30 × 82.3 = 106.99, × 82.5 = 107.25, a half that goes up, × 82.6 = 107.38, × 82.9 = 107.77.
        var other = Record(104, 60);
        foreach (var today in new[] { 82.3m, 82.5m, 82.6m, 82.9m })
        {
            yield return Of($"The best ratio is another record's, at {today.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg today", Record(105, 100), [Typed(90, 100), Typed(80, 60), Typed(today, 0)], Record(105, 100), other, Record(150, 300));
        }

        yield return Of("The PR is not among the records given", pr, [Typed(80, 100), Typed(70, 0)]);
        yield return Of("A record of the next day does not count", pr, [Typed(80, 100), Typed(70, 0)], pr, Record(200, -1));
        yield return Of("A record of today counts", pr, [Typed(80, 100), Typed(70, 0)], pr, Record(130, 0));
        yield return Of("Of equal ratios, the heaviest", Record(140, 100), [Typed(80, 100), Typed(84, 50), Typed(70, 0)], Record(140, 100), Record(147, 50));
        yield return Of("Of equal ratios, the heaviest, given first", Record(140, 100), [Typed(80, 100), Typed(84, 50), Typed(70, 0)], Record(147, 50), Record(140, 100));
        yield return Of("Of equal ratios, the heaviest is the oldest", Record(147, 100), [Typed(84, 100), Typed(80, 50), Typed(70, 0)], Record(140, 50), Record(147, 100));
        yield return Of("Of equal ratios and loads, the latest", Record(140, 100), [Typed(80, 100), Typed(80, 50), Typed(70, 0)], Record(140, 100), Record(140, 50));
        yield return Of("Of equal ratios and loads, the latest, given first", Record(140, 50), [Typed(80, 100), Typed(80, 50), Typed(70, 0)], Record(140, 50), Record(140, 100));

        // 140 / 80 is 1.75; 100.4 / 80 is 1.255 and 100.2 / 80 is 1.2525.
        foreach (var load in new[] { 100.4m, 101.2m, 100.2m, 0.4m, 0.3m })
        {
            yield return Of($"{load.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg for 80 kg", Record(load, 100), [Typed(80, 100), Typed(70, 0)]);
        }
    }

    private static BodyWeight Typed(decimal kg, int daysAgo) => BodyWeight.Typed(new(kg, Today.AddDays(-daysAgo)), Now);

    private static BodyWeight Received(decimal kg, int daysAgo) => BodyWeight.Receive(new(Now.AddDays(-daysAgo), kg, null, null), Now);

    private static BodyWeight Deleted(decimal kg, int daysAgo)
    {
        var weight = Received(kg, daysAgo);
        weight.Forget(Now);
        return weight;
    }

    private static RepMaxRecord Record(decimal kg, int daysAgo) => MadeUp.Record(Squat, 1, kg, Today.AddDays(-daysAgo));

    private static Case Of(string name, RepMaxRecord pr, BodyWeight[] weights, params RepMaxRecord[] records)
    {
        var from = Today.AddDays(-10);
        return new(name, new { weights, pr, records, today = Today, from }, () =>
        {
            var ofDay = WeightOfDay.Of(weights);
            return new
            {
                isEmpty = ofDay.IsEmpty,
                first = ofDay.First,
                on = ofDay.On(Today),
                curve = ofDay.Curve(from, Today.AddDays(3)).Select(c => new { c.Day, c.Kg }),
                ratio = ofDay.RatioOf(pr),
                sincePr = WeightSincePr.Of(ofDay, pr, records, Today),
            };
        });
    }
}
