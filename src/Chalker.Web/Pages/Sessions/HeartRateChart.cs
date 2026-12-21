using System.Globalization;
using System.Net;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The heart rate of a watch's workout over its time (#901, ADR 0061 section 3), drawn as SVG by the server in the style
/// of the PR chart (<c>.load-chart</c>; no script, no library: ADR 0002). One neutral line through the steps of
/// <see cref="Workout.HeartRateStepSeconds"/> seconds, broken where the watch measured nothing; the five zones, when the
/// watch gave them, are bands behind it in Polar's colours, each with its name at the right; the highest point is marked
/// only when the maximum is shown (not at the wrist).
/// </summary>
internal static class HeartRateChart
{
    private const double Left = 26, Right = 272, Top = 12, Bottom = 112;

    /// <summary>The points drawn at most: a phone's width, a few kilobytes of page.</summary>
    private const int MaxPoints = 240;

    /// <summary>The minutes between two times on the axis, the shortest that keeps six at most.</summary>
    private static readonly int[] TimeSteps = [1, 2, 5, 10, 15, 20, 30, 60, 120, 240];

    /// <param name="workout">A workout with its heart rate samples.</param>
    /// <param name="zone">The athlete's zone (ADR 0043): the times on the axis.</param>
    /// <param name="describe">The text read in place of the chart, given the time of the highest step.</param>
    /// <param name="maximum">The title of the highest point, given the time of the highest step; null not to mark it.</param>
    public static IHtmlContent Render(Workout workout, TimeZoneInfo zone, Func<string, string> describe, Func<string, string>? maximum)
    {
        var steps = workout.HeartRate!;
        var values = steps.Where(v => v is not null).Select(v => (double)v!.Value).ToList();
        var zones = workout.ZoneLowerLimits is { } lowers && workout.ZoneUpperLimits is { } uppers ? (Lowers: lowers, Uppers: uppers) : default;
        var low = Math.Min(values.Min(), zones.Lowers?.Min() ?? double.MaxValue);
        var high = Math.Max(values.Max(), zones.Uppers?.Max() ?? double.MinValue);
        low = Math.Floor(low / 10) * 10;
        high = Math.Max(Math.Ceiling(high / 10) * 10, low + 40);
        var tick = high - low <= 80 ? 20 : 40;

        // The whole workout, or as far as the samples go when they go further.
        var seconds = Math.Max(Math.Max(workout.DurationSeconds, (steps.Length - 1) * Workout.HeartRateStepSeconds), 1);
        double X(double second) => Left + second / seconds * (Right - Left);
        double Y(double bpm) => Bottom - (bpm - low) / (high - low) * (Bottom - Top);
        string Clock(double second) => TimeZoneInfo.ConvertTime(workout.StartsAt.AddSeconds(second), zone).ToString("H:mm", CultureInfo.InvariantCulture);

        var peak = Array.IndexOf(steps, steps.Max());
        var peakAt = Clock(peak * Workout.HeartRateStepSeconds);
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart" viewBox="0 0 290 136" role="img" aria-label="{Attr(describe(peakAt))}">""");
        if (zones.Lowers is not null)
        {
            for (var i = 0; i < Workout.Zones; i++)
            {
                var (top, bottom) = (Y(zones.Uppers![i]), Y(zones.Lowers[i]));
                svg.Append(CultureInfo.InvariantCulture, $"""<rect class="hr-band hr-band-{i + 1}" x="{Left}" y="{N(top)}" width="{Right - Left}" height="{N(bottom - top)}"/><text class="lc-tick" x="276" y="{N((top + bottom) / 2 + 4)}">Z{i + 1}</text>""");
            }
        }

        for (var bpm = Math.Ceiling(low / tick) * tick; bpm <= high; bpm += tick)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid" x1="{Left}" x2="{Right}" y1="{N(Y(bpm))}" y2="{N(Y(bpm))}"/><text class="lc-tick" x="20" y="{N(Y(bpm) + 4)}" text-anchor="end">{bpm}</text>""");
        }

        // At most six times along the axis, from the start.
        var every = TimeSteps.Select(m => m * 60).FirstOrDefault(s => seconds / s < 6, TimeSteps[^1] * 60);
        for (var at = 0; at <= seconds; at += every)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(X(at))}" y="133" text-anchor="middle">{Clock(at)}</text>""");
        }

        foreach (var line in Lines(steps))
        {
            svg.Append("<polyline class=\"lc-line\" points=\"").AppendJoin(' ', line.Select(p => string.Create(CultureInfo.InvariantCulture, $"{N(X(p.Second))},{N(Y(p.Bpm))}"))).Append("\"/>");
        }

        if (maximum is not null)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<circle class="lc-pt" cx="{N(X(peak * Workout.HeartRateStepSeconds))}" cy="{N(Y(steps[peak]!.Value))}" r="4.5"><title>{Attr(maximum(peakAt))}</title></circle>""");
        }

        return new HtmlString(svg.Append("</svg>").ToString());
    }

    /// <summary>
    /// The stretches of the line, each a run of measured steps, at most <see cref="MaxPoints"/> points in all: each point
    /// the mean of a few steps, from its first step; a group without a value breaks the line.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(double Second, double Bpm)>> Lines(IReadOnlyList<short?> steps)
    {
        var group = Math.Max(1, (steps.Count + MaxPoints - 1) / MaxPoints);
        var lines = new List<IReadOnlyList<(double, double)>>();
        var current = new List<(double, double)>();
        for (var first = 0; first < steps.Count; first += group)
        {
            var measured = steps.Skip(first).Take(group).Where(v => v is not null).Select(v => (double)v!.Value).ToList();
            if (measured.Count == 0)
            {
                Close();
                continue;
            }

            current.Add((first * Workout.HeartRateStepSeconds, measured.Average()));
        }

        Close();
        return lines;

        void Close()
        {
            if (current.Count > 1)
            {
                lines.Add(current);
            }

            current = [];
        }
    }

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Attr(string text) => WebUtility.HtmlEncode(text);
}
