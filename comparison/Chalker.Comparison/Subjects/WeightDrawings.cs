using Chalker.Web.Pages.Prs;
using Chalker.Web.Resources;

namespace Chalker.Comparison.Subjects;

/// <summary>The weight under the records, and the months under it: <see cref="WeightChart"/>. Its description in words is left out.</summary>
internal sealed class WeightDrawings : Subject
{
    private static readonly DateOnly From = new(2026, 10, 14);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A single day", [(0, 80m)], [0]);
        yield return Of("Four kilos at least", [(0, 80m), (1, 80.4m), (2, 81.9m)], [1]);
        yield return Of("Four kilos on whole lines", [(0, 80m), (30, 84m)], []);
        yield return Of("A little over a line", [(0, 79.99m), (1, 84.01m)], [0, 1]);
        yield return Of("A mean that does not end", [(0, 74.5766666666666666666666667m), (1, 74.60m), (2, 74.7m)], [0]);
        yield return Of("Days without a weight break the line, a day alone has none", [(0, 80m), (1, 80.5m), (3, 81m), (5, 81.5m), (6, 81.6m), (7, 82m), (60, 78.2m)], [3, 7]);

        // Every 1, 2, 3, 6 or 12 months, then every few Januaries: four of them at most.
        foreach (var (from, to) in new (DateOnly, DateOnly)[]
        {
            (new(2026, 10, 14), new(2026, 10, 30)), (new(2026, 10, 1), new(2026, 10, 1)), (new(2026, 10, 1), new(2027, 1, 31)), (new(2026, 9, 2), new(2027, 1, 1)), (new(2026, 9, 1), new(2027, 1, 1)),
            (new(2026, 5, 3), new(2027, 1, 1)), (new(2026, 5, 1), new(2027, 1, 1)), (new(2026, 2, 1), new(2027, 1, 31)), (new(2026, 1, 1), new(2027, 1, 1)), (new(2025, 2, 1), new(2027, 1, 1)), (new(2025, 1, 1), new(2027, 1, 1)),
            (new(2023, 2, 1), new(2027, 1, 1)), (new(2023, 1, 1), new(2027, 1, 1)), (new(2016, 12, 31), new(2026, 6, 1)), (new(2027, 12, 1), new(2028, 1, 1)),
        })
        {
            yield return new($"Months from {from:yyyy-MM-dd} to {to:yyyy-MM-dd}", new { from, to }, () => WeightChart.Months(from, to).Select(m => new { m.Month, m.WithYear }));
        }
    }

    private static Case Of(string name, (int Day, decimal Kg)[] days, int[] marked)
    {
        var curve = days.Select(d => new { Day = From.AddDays(d.Day), d.Kg }).ToList();
        var points = curve.Where(c => marked.Contains(c.Day.DayNumber - From.DayNumber)).ToList();
        return new(name, new { curve, points }, () => Drawing.Of(WeightChart.Render([.. curve.Select(c => (c.Day, c.Kg))], [.. points.Select(p => (p.Day, p.Kg, "Point"))], new Keys<Prs>(), "d MMM")).Skip(1));
    }
}
