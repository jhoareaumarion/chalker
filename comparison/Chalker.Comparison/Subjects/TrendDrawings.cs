using Chalker.Domain;
using Chalker.Web.Pages.Trends;
using Chalker.Web.Resources;

namespace Chalker.Comparison.Subjects;

/// <summary>The charts of the trends, and how they write a gap and a load: <see cref="TrendCharts"/>.</summary>
internal sealed class TrendDrawings : Subject
{
    private static readonly DateOnly Today = MadeUpNights.Today;

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing", [0, 0, 0, 0, 0, 0, 0, 0], null);
        yield return Of("Eight blocks and their mean", [820, 0, 1240, 955, 1310, 760, 1105, 1033], 1032.5);
        yield return Of("The mean over every block", [0, 0, 0, 0, 0, 0, 0, 3], 10.25);

        // The scale: 4 ticks at most, of 1, 2, 2.5 or 5 times a power of ten.
        foreach (var highest in new[] { 1, 4, 5, 8, 9, 20, 21, 40, 41, 80, 81, 100, 101, 200, 201, 400, 401, 1000, 1001, 2000, 2001, 4001, 10001 })
        {
            yield return Of($"A highest load of {highest}", [highest, 0, 0, 0, 0, 0, 0, highest / 2], null);
        }

        // The gaps of the nights around 0: 20 % at least, by 10 then by 20.
        foreach (var widest in new[] { 0.031, 0.2, 0.201, 0.4, 0.405, -0.65, 1.2 })
        {
            yield return Of($"Gaps up to {widest.ToString(System.Globalization.CultureInfo.InvariantCulture)}", [820, 640, 1240, 955, 1310, 760, 1105, 1033], 1032.5, Points(i => i == 30 ? widest : 0.02 * (i % 3), i => -0.01 * (i % 4)));
        }

        yield return Of("The widest gap is one of the heart rate", [820, 640, 1240, 955, 1310, 760, 1105, 1033], null, Points(i => 0.05, i => i == 12 ? -0.33 : 0));
        yield return Of("Days without a value break the lines, a day alone has none", [820, 640, 1240, 955, 1310, 760, 1105, 1033], null, Points(i => i is < 20 or 25 or 27 or 28 or 40 ? null : 0.01 * (i % 7), i => i is 0 or 1 or > 50 ? 0.03 : null));
        yield return Of("Without a heart rate today", [820, 640, 1240, 955, 1310, 760, 1105, 1033], null, Points(i => -0.05, i => i == 55 ? null : 0.1));
        yield return Of("The lowest gap comes twice: the first day", [820, 640, 1240, 955, 1310, 760, 1105, 1033], null, Points(i => i is 10 or 40 ? -0.15 : 0, i => null));
        yield return Of("Bands active today only", [820, 640, 1240, 955, 1310, 760, 1105, 1033], null, Points(i => i == 55 ? 0.125 : null, i => i == 55 ? -0.125 : null));

        double[] values = [0, 0.004, 0.005, 0.0051, -0.004, -0.005, -0.0051, 0.125, 0.135, -0.125, -0.135, 1.5, 12.345];
        yield return new("Gaps in words", new { values }, () => values.Select(TrendCharts.Gap));
        double[] loads = [0, 0.4, 0.5, 1.5, 2.5, 999.5, 1240, 1234567];
        yield return new("Loads in words", new { loads }, () => loads.Select(TrendCharts.Whole));
    }

    private static NightGaps[] Points(Func<int, double?> rmssd, Func<int, double?> heartRate) =>
        [.. Enumerable.Range(0, 56).Select(i => new NightGaps(Domain.Trends.FirstDay(Today).AddDays(i), rmssd(i), heartRate(i), "polar"))];

    private static Case Of(string name, int[] loads, double? mean, NightGaps[]? points = null)
    {
        var trend = new LoadTrend([.. loads.Select((load, i) => new LoadBlock(Domain.Trends.FirstDay(Today).AddDays(7 * i), load, 0, null))], mean);
        return new(name, new { trend, points }, () => new
        {
            load = Drawing.Of(TrendCharts.Load(trend, new Keys<Sessions>())),
            nights = points is null ? null : Drawing.Of(TrendCharts.Nights(points, trend, new Keys<Sessions>())),
        });
    }
}
