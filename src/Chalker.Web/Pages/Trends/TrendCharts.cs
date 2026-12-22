using System.Globalization;
using System.Net;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Trends;

/// <summary>
/// The charts of « Tendances » (#911, ADR 0061 section 6), drawn as SVG by the server in the style of the PR chart
/// (<c>.load-chart</c>; no script, no library: ADR 0002). The load of the blocks of 7 days as bars, the last 7 days in the full hue
/// and the blocks before soft (#1012), the mean of the 4 blocks before as a dashed reference over them, never a limit, and no colour for a rise or a
/// fall. The nights' gaps as two lines over the same bars, faint.
/// </summary>
internal static class TrendCharts
{
    private const double Left = 34, Right = 272, Top = 10, Bottom = 116;

    private const double Slot = (Right - Left) / Domain.Trends.Blocks, BarWidth = 18.4;

    /// <summary>The load of the blocks of 7 days: bars, the mean line once there is a mean, a date under every other block.</summary>
    public static IHtmlContent Load(LoadTrend trend, IStringLocalizer text)
    {
        var top = LoadTop(trend);
        var blocks = trend.Blocks;
        var svg = Open(text["Trends.Chart.Load", Day(blocks[0].Start), Whole(blocks.Min(w => w.Load)), Whole(blocks.Max(w => w.Load))]);
        var step = top.Step;
        for (var load = 0; load <= top.Max; load += step)
        {
            var y = Y(load, top.Max);
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid" x1="{Left}" x2="{Right}" y1="{N(y)}" y2="{N(y)}"/><text class="lc-tick" x="28" y="{N(y + 4)}" text-anchor="end">{Whole(load)}</text>""");
        }

        Bars(svg, trend, top.Max, faint: false, text);
        if (trend.Mean is { } mean)
        {
            var y = Y(mean, top.Max);
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="tr-mean" x1="{N(Left + (Slot * (Domain.Trends.Blocks - 1 - Domain.Trends.MeanBlocks)) + 2)}" x2="{N(Left + (Slot * (Domain.Trends.Blocks - 1)) - 2)}" y1="{N(y)}" y2="{N(y)}"/>""");
        }

        Dates(svg, trend);
        return Close(svg);
    }

    /// <summary>
    /// The 7-night gaps of the RMSSD and of the heart rate, one point a day, broken where the bands are not active, over
    /// the load in faint bars; today's RMSSD marked.
    /// </summary>
    public static IHtmlContent Nights(IReadOnlyList<NightGaps> points, LoadTrend trend, IStringLocalizer text)
    {
        var today = points[^1];
        var lowest = points.Where(p => p.Rmssd is not null).MinBy(p => p.Rmssd!.Value)!;
        var description = text["Trends.Nights.Aria", Day(points[0].Day), Gap(lowest.Rmssd!.Value), Day(lowest.Day), Gap(today.Rmssd!.Value),
            today.HeartRate is { } rate ? text["Trends.Nights.Aria.HeartRate", Gap(rate)].Value : ""];
        var svg = Open(description);
        Bars(svg, trend, LoadTop(trend).Max, faint: true, text);

        // Symmetric around 0 %, ±20 % at least, in whole ticks.
        var widest = points.SelectMany(p => new[] { p.Rmssd, p.HeartRate }).OfType<double>().Select(Math.Abs).DefaultIfEmpty(0).Max() * 100;
        var tick = widest <= 20 ? 10 : 20;
        var bound = Math.Max(20, Math.Ceiling(widest / tick) * tick);
        double GapY(double gap) => ((Top + Bottom) / 2) - (gap * 100 / bound * ((Bottom - Top) / 2));
        for (var percent = -bound; percent <= bound; percent += tick)
        {
            var y = GapY(percent / 100);
            var zero = percent == 0 ? " tr-zero" : "";
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid{zero}" x1="{Left}" x2="{Right}" y1="{N(y)}" y2="{N(y)}"/><text class="lc-tick" x="28" y="{N(y + 4)}" text-anchor="end">{Gap(percent / 100)}</text>""");
        }

        var dayWidth = (Right - Left) / points.Count;
        double X(int index) => Left + ((index + 0.5) * dayWidth);
        foreach (var line in Lines(points.Select(p => p.Rmssd).ToList()))
        {
            Polyline(svg, "lc-line", line.Select(p => (X(p.Index), GapY(p.Gap))));
        }

        foreach (var line in Lines(points.Select(p => p.HeartRate).ToList()))
        {
            Polyline(svg, "lc-line lc-line-open", line.Select(p => (X(p.Index), GapY(p.Gap))));
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<circle class="lc-pt" cx="{N(X(points.Count - 1))}" cy="{N(GapY(today.Rmssd.Value))}" r="4"><title>{Attr(text["Trends.Nights.Point", Gap(today.Rmssd.Value)])}</title></circle>""");
        Dates(svg, trend);
        return Close(svg);
    }

    /// <summary>A gap as the page writes it: « +18 % », « −4 % », « 0 % », with the minus sign and a narrow space.</summary>
    public static string Gap(double gap) => Math.Round(gap * 100, MidpointRounding.AwayFromZero) switch
    {
        < 0 and var below => string.Create(CultureInfo.InvariantCulture, $"\u2212{-below:0}\u202f%"),
        > 0 and var above => string.Create(CultureInfo.InvariantCulture, $"+{above:0}\u202f%"),
        _ => "0\u202f%",
    };

    /// <summary>A whole number with the separators of the athlete's culture (« 1 240 »).</summary>
    public static string Whole(double value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>A date on the axis and in the words of a chart (« 26 oct. »).</summary>
    public static string Day(DateOnly day) => day.ToString("d MMM", CultureInfo.CurrentCulture);

    /// <summary>The top of the load's scale, in whole ticks of 1, 2, 2.5 or 5 × 10ⁿ, four at most.</summary>
    private static (int Max, int Step) LoadTop(LoadTrend trend)
    {
        var highest = Math.Max(trend.Blocks.Max(w => w.Load), trend.Mean ?? 0);
        for (var power = 1; ; power *= 10)
        {
            foreach (var step in new[] { power, 2 * power, (5 * power) / 2, 5 * power }.Where(s => s > 0))
            {
                var ticks = (int)Math.Ceiling(highest / step);
                if (ticks <= 4)
                {
                    return (Math.Max(ticks, 1) * step, step);
                }
            }
        }
    }

    private static double Y(double load, int max) => Bottom - (load / max * (Bottom - Top));

    private static void Bars(StringBuilder svg, LoadTrend trend, int max, bool faint, IStringLocalizer text)
    {
        for (var i = 0; i < trend.Blocks.Count; i++)
        {
            var block = trend.Blocks[i];
            var now = !faint && i == trend.Blocks.Count - 1;
            var y = Y(block.Load, max);
            var kind = (faint ? " tr-bar-faint" : "") + (now ? " tr-bar-now" : "");
            var title = now ? text["Trends.Chart.Now", Whole(block.Load)] : text["Trends.Chart.Block", Day(block.Start), Day(block.Start.AddDays(6)), Whole(block.Load)];
            svg.Append(CultureInfo.InvariantCulture, $"""<rect class="tr-bar{kind}" x="{N(Left + (i * Slot) + ((Slot - BarWidth) / 2))}" y="{N(y)}" width="{N(BarWidth)}" height="{N(Bottom - y)}" rx="2"><title>{Attr(title)}</title></rect>""");
        }
    }

    // The first day of every other block, from the first.
    private static void Dates(StringBuilder svg, LoadTrend trend)
    {
        for (var i = 0; i < trend.Blocks.Count; i += 2)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(Left + ((i + 0.5) * Slot))}" y="133" text-anchor="middle">{Attr(Day(trend.Blocks[i].Start))}</text>""");
        }
    }

    /// <summary>The runs of days with a value, each of two points at least.</summary>
    private static IEnumerable<List<(int Index, double Gap)>> Lines(List<double?> values)
    {
        var current = new List<(int, double)>();
        for (var i = 0; i <= values.Count; i++)
        {
            if (i < values.Count && values[i] is { } value)
            {
                current.Add((i, value));
                continue;
            }

            if (current.Count > 1)
            {
                yield return current;
            }

            current = [];
        }
    }

    private static void Polyline(StringBuilder svg, string kind, IEnumerable<(double X, double Y)> points) =>
        svg.Append("<polyline class=\"").Append(kind).Append("\" points=\"").AppendJoin(' ', points.Select(p => $"{N(p.X)},{N(p.Y)}")).Append("\"/>");

    private static StringBuilder Open(string description) =>
        new StringBuilder().Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart" viewBox="0 0 280 136" role="img" aria-label="{Attr(description)}">""");

    private static HtmlString Close(StringBuilder svg) => new(svg.Append("</svg>").ToString());

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Attr(string text) => WebUtility.HtmlEncode(text);
}
