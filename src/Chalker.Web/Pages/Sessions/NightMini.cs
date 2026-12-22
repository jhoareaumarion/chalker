using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The mini scale of a row of the card « Avant ta séance » (#961, mockup #956), drawn as SVG by the server: no script,
/// no library (ADR 0002). A track with the athlete's usual values as a band and a dot for the value, or a night filled
/// up to its value with the usual duration dashed. The position says it, never a colour alone, and the row says the same
/// in words; the text read in its place is the <c>aria-label</c>.
/// </summary>
internal static class NightMini
{
    private const double Left = 2, Width = 96;

    /// <summary>A value against a band of usual values, on a track from below both to above both, in steps of 5.</summary>
    public static IHtmlContent Band(double value, double low, double high, string description)
    {
        var from = Math.Floor(Math.Min(value, low) * 0.9 / 5) * 5;
        var to = Math.Max(Math.Ceiling(Math.Max(value, high) * 1.1 / 5) * 5, from + 5);
        double X(double v) => Left + ((v - from) / (to - from) * Width);
        return Draw(description, $"""<rect class="prep-band" x="{N(X(low))}" y="4" width="{N(X(high) - X(low))}" height="6"/><circle class="lc-pt" cx="{N(X(value))}" cy="7" r="4"/>""");
    }

    /// <summary>A duration in hours from 0, filled up to <paramref name="hours"/>, the usual one dashed; the track ends at 10 h, or the hour after both.</summary>
    public static IHtmlContent Filled(double hours, double usual, string description)
    {
        var to = Math.Max(10, Math.Ceiling(Math.Max(hours, usual)) + 1);
        double X(double h) => Left + (h / to * Width);
        return Draw(description, $"""<rect class="prep-fill" x="{N(Left)}" y="4" width="{N(X(hours) - Left)}" height="6" rx="3"/><path class="prep-usual" d="M{N(X(usual))} 1V13"/><circle class="lc-pt" cx="{N(X(hours))}" cy="7" r="4"/>""");
    }

    private static HtmlString Draw(string description, string marks) => new(
        $"""<svg class="prep-mini" viewBox="0 0 100 14" role="img" aria-label="{WebUtility.HtmlEncode(description)}"><rect class="prep-track" x="2" y="4" width="96" height="6" rx="3"/>{marks}</svg>""");

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
