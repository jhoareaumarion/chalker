using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A horizontal gauge of the card « Avant ta séance » (#909, mockup #908, look A), drawn as SVG by the server in the
/// style of the PR chart (<c>.load-chart</c>; no script, no library: ADR 0002). A track, the athlete's usual values as
/// a band with their limits written under its edges, or a night filled up to its value with the usual duration marked,
/// and one marker with its value above. The position on the scale and the figures say it, never a colour alone; the
/// text read in its place is its <c>aria-label</c>.
/// </summary>
internal static class NightGauge
{
    private const double Left = 16, Right = 264, Width = Right - Left;

    /// <summary>The width of a character of the labels, to keep a label inside the track and its ticks apart.</summary>
    private const double CharWidth = 6.4;

    /// <summary>
    /// A value against a band of usual values, on a track from below both to above both, in steps of 5.
    /// <paramref name="label"/> is written above the marker, <paramref name="unit"/> after the last tick.
    /// </summary>
    public static IHtmlContent Band(double value, double low, double high, string label, string unit, string description)
    {
        var from = Math.Floor(Math.Min(value, low) * 0.9 / 5) * 5;
        var to = Math.Max(Math.Ceiling(Math.Max(value, high) * 1.1 / 5) * 5, from + 5);
        double X(double v) => Left + ((v - from) / (to - from) * Width);
        var (lowX, highX, at) = (X(low), X(high), X(value));
        var svg = Open(description);
        svg.Append(CultureInfo.InvariantCulture, $"""<rect class="prep-band" x="{N(lowX)}" y="24" width="{N(highX - lowX)}" height="14"/>""");
        Marker(svg, at, label);
        var first = Whole(from);
        var last = $"{Whole(to)}\u202f{unit}";
        // An end of the track whose figure would run into a limit of the band keeps its place without it.
        if (lowX - Left > (first.Length + 2) * CharWidth)
        {
            Tick(svg, Left, first, "start");
        }

        if (Right - highX > (last.Length + 2) * CharWidth * 0.75)
        {
            Tick(svg, Right, last, "end");
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick prep-edge" x="{N(lowX)}" y="58" text-anchor="middle">{Whole(low)}</text>""");
        svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick prep-edge" x="{N(highX)}" y="58" text-anchor="middle">{Whole(high)}</text>""");
        return Close(svg);
    }

    /// <summary>
    /// A duration in hours from 0, filled up to <paramref name="hours"/>, with the usual one marked by a dashed tick
    /// and <paramref name="usualLabel"/>; the track ends at 10 h, or the hour after both.
    /// </summary>
    public static IHtmlContent Filled(double hours, double usual, string label, string usualLabel, string hourUnit, string description)
    {
        var to = Math.Max(10, Math.Ceiling(Math.Max(hours, usual)) + 1);
        double X(double h) => Left + (h / to * Width);
        var (at, usualX) = (X(hours), X(usual));
        var svg = Open(description);
        svg.Append(CultureInfo.InvariantCulture, $"""<rect class="prep-fill" x="{Left}" y="24" width="{N(at - Left)}" height="14" rx="7"/>""");
        svg.Append(CultureInfo.InvariantCulture, $"""<path class="prep-usual" d="M{N(usualX)} 19V43"/>""");
        // The words of the usual duration end at its tick, or start there when the tick is too far left for them.
        var usualWidth = usualLabel.Length * CharWidth;
        var ends = usualX - Left > usualWidth;
        Tick(svg, ends ? usualX + 4 : usualX - 4, usualLabel, ends ? "end" : "start");
        Marker(svg, at, label);
        if (!ends || usualX - usualWidth > Left + (2 * CharWidth))
        {
            Tick(svg, Left, "0", "start");
        }

        var last = $"{Whole(to)}\u202f{hourUnit}";
        if ((ends ? usualX + 4 : usualX - 4 + usualWidth) < Right - ((last.Length + 1) * CharWidth))
        {
            Tick(svg, Right, last, "end");
        }

        return Close(svg);
    }

    private static StringBuilder Open(string description) => new StringBuilder()
        .Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart prep-gauge" viewBox="0 0 280 66" role="img" aria-label="{WebUtility.HtmlEncode(description)}">""")
        .Append(CultureInfo.InvariantCulture, $"""<rect class="prep-track" x="{Left}" y="24" width="{Width}" height="14" rx="7"/>""");

    private static HtmlString Close(StringBuilder svg) => new HtmlString(svg.Append("</svg>").ToString());

    // The marker of the value, and its figure above it, kept inside the track.
    private static void Marker(StringBuilder svg, double at, string label)
    {
        var half = label.Length * CharWidth / 2;
        var x = Math.Clamp(at, Left + half, Math.Max(Left + half, Right - half));
        svg.Append(CultureInfo.InvariantCulture, $"""<path class="prep-marker" d="M{N(at)} 18V44"/><circle class="lc-pt" cx="{N(at)}" cy="31" r="5"/>""");
        svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-label" x="{N(x)}" y="12" text-anchor="middle">{WebUtility.HtmlEncode(label)}</text>""");
    }

    private static void Tick(StringBuilder svg, double x, string text, string anchor) =>
        svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(x)}" y="58" text-anchor="{anchor}">{WebUtility.HtmlEncode(text)}</text>""");

    private static string Whole(double value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
