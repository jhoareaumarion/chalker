using System.Globalization;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages;

/// <summary>
/// The small charts of the tiles of « Forme » (#1005, ADR 0064 section 3), drawn as SVG by the server: no script, no
/// library (ADR 0002). They are decoration (<c>aria-hidden</c>): the figure and its words are in the tile's text.
/// Bars from zero, the mean or the usual value dashed over them, never a limit, and no colour for a rise or a fall.
/// </summary>
internal static class FormeCharts
{
    private const double Height = 24, Top = 2;

    /// <summary>The 8 blocks of 7 days as bars, the last 7 days in the full hue; the mean of the 4 blocks before dashed.</summary>
    public static IHtmlContent Load(LoadTrend trend)
    {
        var max = Math.Max(trend.Blocks.Max(b => b.Load), trend.Mean ?? 0);
        var svg = Open();
        if (max > 0)
        {
            Bars(svg, trend.Blocks.Select(b => (double?)b.Load).ToList(), max, "kpi-bar", "kpi-bar-last", 12.5, 9.5, nonScaling: true);
            if (trend.Mean is { } mean)
            {
                Mean(svg, Y(mean, max));
            }
        }

        return Close(svg);
    }

    /// <summary>The 7 last nights from zero, the last one in the full hue; the usual duration dashed.</summary>
    public static IHtmlContent Sleep(NightsWeek week)
    {
        var usual = week.UsualSeconds;
        var max = Math.Max(week.Seconds.Max() ?? 0, usual ?? 0);
        var svg = Open();
        if (max > 0)
        {
            Bars(svg, week.Seconds.Select(s => (double?)s).ToList(), max, "kpi-sbar", "kpi-sbar-last", 14.3, 11.3, nonScaling: false);
            if (usual is { } line)
            {
                Mean(svg, Y(line, max));
            }
        }

        return Close(svg);
    }

    /// <summary>The usual zone as a band, the RMSSD of the last 7 nights as a line over it, broken where a night has none.</summary>
    public static IHtmlContent Rmssd(NightsWeek week, NightBand band)
    {
        var values = week.Rmssd.OfType<double>().Append(band.Low).Append(band.High).ToList();
        var (low, high) = (values.Min(), values.Max());
        var span = Math.Max(high - low, 1e-6);
        double At(double value) => 22 - ((value - low) / span * 20);
        var svg = Open();
        svg.Append(CultureInfo.InvariantCulture, $"""<rect class="kpi-band" x="0" y="{N(At(band.High))}" width="100" height="{N(At(band.Low) - At(band.High))}" vector-effect="non-scaling-stroke"/>""");
        var path = new StringBuilder();
        var broken = true;
        for (var i = 0; i < week.Rmssd.Count; i++)
        {
            if (week.Rmssd[i] is not { } value)
            {
                broken = true;
                continue;
            }

            path.Append(CultureInfo.InvariantCulture, $"{(broken ? "M" : " L")}{N(2 + (16 * i))} {N(At(value))}");
            broken = false;
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<path class="kpi-line" d="{path}" vector-effect="non-scaling-stroke"/>""");
        return Close(svg);
    }

    private static double Y(double value, double max) => Height - (value / max * (Height - Top));

    private static void Bars(StringBuilder svg, List<double?> values, double max, string soft, string last, double slot, double width, bool nonScaling)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] is not > 0)
            {
                continue;
            }

            var y = Y(values[i]!.Value, max);
            var kind = i == values.Count - 1 ? last : soft;
            svg.Append(CultureInfo.InvariantCulture, $"""<rect class="{kind}" x="{N(1.5 + (slot * i))}" y="{N(y)}" width="{N(width)}" height="{N(Height - y)}" rx="1.5"{(nonScaling ? " vector-effect=\"non-scaling-stroke\"" : "")}/>""");
        }
    }

    private static void Mean(StringBuilder svg, double y) =>
        svg.Append(CultureInfo.InvariantCulture, $"""<path class="kpi-mean" d="M0 {N(y)}H100" vector-effect="non-scaling-stroke"/>""");

    private static StringBuilder Open() =>
        new("""<svg class="kpi-spark" viewBox="0 0 100 24" preserveAspectRatio="none" aria-hidden="true" focusable="false">""");

    private static HtmlString Close(StringBuilder svg) => new(svg.Append("</svg>").ToString());

    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
}
