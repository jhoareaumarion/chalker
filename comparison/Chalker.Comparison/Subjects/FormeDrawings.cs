using Chalker.Domain;
using Chalker.Web.Pages;

namespace Chalker.Comparison.Subjects;

/// <summary>The small charts of the tiles of the home page: <see cref="FormeCharts"/>.</summary>
internal sealed class FormeDrawings : Subject
{
    private static readonly double?[] Rmssd = [52, 61.5, 48.25, 70, 55, 58.5, 63];

    private static readonly int?[] Seconds = [27000, 25200, 21600, 30600, 26100, 28800, 24300];

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing", [0, 0, 0, 0, 0, 0, 0, 0], null, [null, null, null, null, null, null, null], null, [null, null, null, null, null, null, null], new(50, 0, 50, 50, 0));
        yield return Of("A usual week", [820, 0, 1240, 955, 1310, 760, 1105, 1033], 1032.5, Seconds, 27000, Rmssd, new(58, 0, 52, 64, 0));
        yield return Of("The lines over every bar", [100, 0, 0, 0, 0, 0, 0, 50], 170.25, Seconds, 32000, Rmssd, new(58, 0, 40, 75, 0));
        yield return Of("Without a line", [100, 0, 0, 0, 0, 0, 0, 0], null, Seconds, null, Rmssd, new(58, 0, 60, 60.0000001, 0));
        yield return Of("Usual values closer than a millionth", [0, 0, 0, 0, 0, 0, 0, 1], null, Seconds, null, [null, null, null, null, null, null, null], new(58, 0, 58, 58.0000005, 0));
        yield return Of("A line only", [0, 0, 0, 0, 0, 0, 0, 0], 12.5, [null, null, null, null, null, null, null], 27000, [null, null, null, null, null, null, null], new(58, 0, 52, 64, 0));
        yield return Of("A mean of 0", [0, 0, 0, 0, 0, 0, 0, 0], 0, [null, null, null, null, null, null, 1], null, [null, null, null, null, null, null, 40], new(58, 0, 52, 64, 0));
        yield return Of("Nights without a value", [1, 2, 3, 4, 5, 6, 7, 8], 5, [27000, null, 21600, 0, null, 28800, null], 27000, [52, null, 48.25, 70, null, null, 63], new(58, 0, 52, 64, 0));
    }

    private static Case Of(string name, int[] loads, double? mean, int?[] seconds, int? usualSeconds, double?[] rmssd, NightBand band)
    {
        var trend = new LoadTrend([.. loads.Select((load, i) => new LoadBlock(MadeUpNights.Today.AddDays(7 * (i - 8)), load, 0, null))], mean);
        var week = new NightsWeek(seconds, rmssd, usualSeconds, "polar");
        return new(name, new { trend, week, band }, () => new
        {
            load = Drawing.Of(FormeCharts.Load(trend)),
            sleep = Drawing.Of(FormeCharts.Sleep(week)),
            rmssd = Lines(Drawing.Of(FormeCharts.Rmssd(week, band))),
        });
    }

    /// <summary>The band, and the lines of two nights at least: nothing shows of a line of one.</summary>
    private static object Lines(IReadOnlyList<string> drawn) =>
        new { band = drawn[1], path = drawn[2].Split('M').Where(line => line.Contains(" L", StringComparison.Ordinal)) };
}
