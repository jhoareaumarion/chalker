using System.Globalization;
using System.Net;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The charts of the card « Avant ta séance » (#961, #986, mockups #956 and #985), drawn as SVG by the server: no script,
/// no library (ADR 0002). A gauge: a track with the athlete's usual values as a band and a dot for the value. The last
/// 7 nights as floating bars from bedtime to wake-up on a clock scale. The position says it, never a colour alone, and
/// the finding says the same in words; the text read in place of a chart is its <c>aria-label</c>.
/// </summary>
internal static class NightMini
{
    private const double Left = 2, Width = 196;

    // The clock scale of the nights, in minutes from noon: 22h to 10h, a line every 4 hours, 6 units an hour.
    private const int From = 600, To = 1320, Step = 240;
    private const double Top = 14, PerMinute = 0.1;

    /// <summary>A value against a band of usual values, on a track from below both to above both, in steps of 5.</summary>
    public static IHtmlContent Band(double value, double low, double high, string description)
    {
        var from = Math.Floor(Math.Min(value, low) * 0.9 / 5) * 5;
        var to = Math.Max(Math.Ceiling(Math.Max(value, high) * 1.1 / 5) * 5, from + 5);
        double X(double v) => Left + ((v - from) / (to - from) * Width);
        return new HtmlString(
            $"""<svg class="prep-mini" viewBox="0 0 200 24" role="img" aria-label="{WebUtility.HtmlEncode(description)}"><rect class="prep-track" x="2" y="6" width="196" height="12" rx="6"/><rect class="prep-band" x="{N(X(low))}" y="6" width="{N(X(high) - X(low))}" height="12"/><circle class="lc-pt" cx="{N(X(value))}" cy="12" r="8"/></svg>""");
    }

    /// <summary>
    /// The last 7 nights, oldest first, as bars from bedtime to wake-up with the wake day's letter under each; the usual
    /// window behind them, neutral; last night's bedtime and wake-up written above and below its bar. A night without
    /// a duration leaves its slot empty. <paramref name="clock"/> writes a time given in minutes from noon.
    /// </summary>
    public static IHtmlContent Bars(LastNight night, Func<int, string> clock, string description)
    {
        double Y(int minutes) => Top + ((Math.Clamp(minutes, From, To) - From) * PerMinute);
        var svg = new StringBuilder($"""<svg class="prep-mini prep-bars" viewBox="8 0 194 104" role="img" aria-label="{WebUtility.HtmlEncode(description)}">""");
        for (var at = From; at <= To; at += Step)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<path class="prep-grid" d="M30 {N(Y(at))}H200"/><text class="prep-axis" x="27" y="{N(Y(at) + 3)}">{WebUtility.HtmlEncode(clock(at))}</text>""");
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<rect class="prep-usual-band" x="30" y="{N(Y(night.UsualBed))}" width="170" height="{N(Y(night.UsualWake) - Y(night.UsualBed))}"/>""");
        for (var i = 0; i < night.Week.Count; i++)
        {
            if (night.Week[i] is not { } span)
            {
                continue;
            }

            var (x, y, bottom) = (32 + (24 * i), Y(span.Bed), Y(span.Wake));
            var last = i == night.Week.Count - 1;
            var day = CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(span.WakeDate.DayOfWeek)[..1].ToUpper(CultureInfo.CurrentCulture);
            svg.Append(CultureInfo.InvariantCulture, $"""<rect class="prep-bar{(last ? " prep-bar-last" : "")}" x="{x}" y="{N(y)}" width="18" height="{N(Math.Max(bottom - y, 1))}" rx="3"/><text class="prep-axis prep-day" x="{x + 9}" y="100">{WebUtility.HtmlEncode(day)}</text>""");
            if (last)
            {
                svg.Append(CultureInfo.InvariantCulture, $"""<text class="prep-axis prep-bar-time" x="{x + 9}" y="{N(y - 3)}">{WebUtility.HtmlEncode(clock(span.Bed))}</text><text class="prep-axis prep-bar-time" x="{x + 9}" y="{N(bottom + 10)}">{WebUtility.HtmlEncode(clock(span.Wake))}</text>""");
            }
        }

        return new HtmlString(svg.Append("</svg>").ToString());
    }

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
