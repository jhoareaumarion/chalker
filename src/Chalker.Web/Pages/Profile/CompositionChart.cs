using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages.Profile;

/// <summary>One mass of the body composition at a weigh-in: its wall-clock instant and its value.</summary>
internal sealed record MassPoint(DateTime At, decimal Kg);

/// <summary>
/// A mass of the body composition over the last 90 days (#833), drawn as SVG by the server in the style of the PR chart
/// (<c>.load-chart</c>; no script, no library: ADR 0002). One neutral line through the weigh-ins, the latest marked; no
/// colour for a gain or a loss, no target, no level. The kilos shown are given by the page, so that both masses cover
/// the same number of kilos and a small change looks small.
/// </summary>
internal static class CompositionChart
{
    /// <summary>The days the chart covers, today included.</summary>
    public const int Days = 90;

    private const double Left = 26, Right = 272, Top = 12, Bottom = 116;

    /// <summary>The kilos a chart covers at least, so that the noise of a scale does not look like a change.</summary>
    private const int MinSpan = 3;

    /// <summary>The kilos each chart covers: the widest of the masses, at least <see cref="MinSpan"/>, in whole ticks.</summary>
    public static (int Span, int Step) Scale(IEnumerable<IReadOnlyList<MassPoint>> series)
    {
        var widest = series.Where(s => s.Count > 0).Select(s => (int)(Math.Ceiling(s.Max(p => p.Kg)) - Math.Floor(s.Min(p => p.Kg)))).DefaultIfEmpty(0).Max();
        var span = Math.Max(MinSpan, widest);
        var step = span <= 6 ? 1 : span <= 12 ? 2 : span <= 30 ? 5 : 10;
        return ((span + step - 1) / step * step, step);
    }

    /// <param name="points">The values, oldest first; two at least.</param>
    /// <param name="today">The athlete's today: the right edge of the chart.</param>
    /// <param name="description">The text read in place of the chart.</param>
    public static IHtmlContent Render(IReadOnlyList<MassPoint> points, DateOnly today, (int Span, int Step) scale, string description, string latest)
    {
        // Centred on the values, on a whole tick, and wide enough for the highest.
        var (span, step) = scale;
        var (min, max) = ((double)points.Min(p => p.Kg), (double)points.Max(p => p.Kg));
        var low = Math.Floor(((min + max) / 2 - span / 2.0) / step) * step;
        low = Math.Min(low, Math.Floor(min / step) * step);
        while (low + span < max)
        {
            low += step;
        }

        var end = today.ToDateTime(TimeOnly.MinValue).AddDays(1);
        double X(DateTime at) => Right - (end - at).TotalDays / Days * (Right - Left);
        double Y(double kg) => Bottom - (kg - low) / span * (Bottom - Top);

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart" viewBox="0 0 280 136" role="img" aria-label="{Attr(description)}">""");
        for (var kg = low; kg <= low + span; kg += step)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid" x1="{Left}" x2="{Right}" y1="{N(Y(kg))}" y2="{N(Y(kg))}"/><text class="lc-tick" x="20" y="{N(Y(kg) + 4)}" text-anchor="end">{kg}</text>""");
        }

        // The first day of each month in the window.
        var first = today.AddDays(1 - Days);
        for (var month = new DateOnly(first.Year, first.Month, 1).AddMonths(first.Day == 1 ? 0 : 1); month <= today; month = month.AddMonths(1))
        {
            var label = month.ToString("d MMM", CultureInfo.CurrentCulture);
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(X(month.ToDateTime(TimeOnly.MinValue)))}" y="133" text-anchor="middle">{Attr(label)}</text>""");
        }

        var line = string.Join(' ', points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{N(X(p.At))},{N(Y((double)p.Kg))}")));
        var last = points[^1];
        svg.Append(CultureInfo.InvariantCulture, $"""<polyline class="lc-line" points="{line}"/><circle class="lc-pt" cx="{N(X(last.At))}" cy="{N(Y((double)last.Kg))}" r="4.5"><title>{Attr(latest)}</title></circle></svg>""");
        return new HtmlString(svg.ToString());
    }

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Attr(string text) => WebUtility.HtmlEncode(text);
}
