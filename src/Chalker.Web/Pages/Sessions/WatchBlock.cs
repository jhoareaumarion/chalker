using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One zone of the histogram of a workout (#901): its number, its limits in bpm, its minutes and its bar's length.</summary>
internal sealed record ZoneRow(int Number, short Lower, short Upper, int Minutes, int Percent);

/// <summary>
/// The « Montre » block of a done session linked to a workout (#901, ADR 0061 section 3): what the watch measured, each
/// part only when the watch gave it. A workout without the pass-through details (another provider, or archived before
/// #877) has no source, dose, graph or zones, and nothing takes their place.
/// </summary>
internal sealed record WatchBlock(
    WorkoutView View,
    string Line,
    int? Dose,
    string? Distance,
    string? DistanceUnit,
    string? PaceLabel,
    string? Pace,
    string? PaceUnit,
    string? HeartRate,
    IHtmlContent? Chart,
    IReadOnlyList<ZoneRow> Zones,
    bool Wrist)
{
    public bool HasFigures => Dose is not null || Distance is not null;

    /// <param name="polarSensor">The athlete's choice of sensor for their Polar workouts (#904), null to infer.</param>
    public static WatchBlock Of(Workout workout, TimeZoneInfo zone, IStringLocalizer text, string? polarSensor)
    {
        var source = workout.SourceFor(polarSensor, PolarSensors.NoRrMeansWrist);
        var view = WorkoutView.Of(workout, zone, text);
        var times = (view.Time, view.End.ToString("HH:mm", CultureInfo.InvariantCulture), view.Minutes);
        var line = source is not null
            ? text["Watch.Line.Source", view.Provider, text["Watch.Source." + source], times.Item1, times.Item2, times.Minutes]
            : text["Watch.Line", view.Provider, times.Item1, times.Item2, times.Minutes];

        // Distance and pace for a cardio sport only.
        var pace = workout.Pace;
        var (distance, distanceUnit) = pace is null || workout.DistanceMeters is not { } meters ? (null, null)
            : pace.Unit is Domain.PaceUnit.Per500Metres or Domain.PaceUnit.Per100Metres ? (meters.ToString("N0", CultureInfo.CurrentCulture), "m")
            : ((meters / 1000m).ToString("0.0", CultureInfo.CurrentCulture), "km");

        var maximum = Workout.ShowsMaximum(source) ? workout.MaximumHeartRate : null;
        var heartRate = (workout.AverageHeartRate, maximum) switch
        {
            ({ } average, { } max) => text["Watch.HeartRate.Both", average, max].Value,
            ({ } average, null) => text["Watch.HeartRate.Average", average].Value,
            (null, { } max) => text["Watch.HeartRate.Max", max].Value,
            _ => null,
        };

        IHtmlContent? chart = null;
        if (workout.HeartRate is { } steps && steps.Any(s => s is not null))
        {
            var span = text["Watch.Chart", times.Item1, times.Item2].Value;
            chart = HeartRateChart.Render(
                workout,
                zone,
                at => Describe(span, workout, maximum, at, text),
                maximum is null ? null : at => text["Watch.Chart.Peak", maximum, at].Value);
        }

        return new(
            view,
            line,
            workout.CardioDose,
            distance,
            distanceUnit,
            pace is null ? null : text[pace.Unit == Domain.PaceUnit.KilometresPerHour ? "Watch.Speed" : "Watch.Pace"].Value,
            pace is null ? null : PaceText(pace),
            pace is null ? null : text["Watch.Pace." + pace.Unit].Value,
            heartRate,
            chart,
            ZoneRows(workout),
            source == Workout.Wrist);
    }

    /// <summary>« 5:23 » for a time per distance, « 28,4 » for kilometres per hour.</summary>
    public static string PaceText(WorkoutPace pace)
    {
        if (pace.Unit == Domain.PaceUnit.KilometresPerHour)
        {
            return pace.Value.ToString("0.0", CultureInfo.CurrentCulture);
        }

        var seconds = (int)Math.Round(pace.Value, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>The five zones, zone 5 first as the chart's bands, each bar against the longest; none without the zones.</summary>
    private static IReadOnlyList<ZoneRow> ZoneRows(Workout workout)
    {
        if (CardioDose.ZoneMinutes(workout.ZoneSeconds) is not { } minutes || workout.ZoneLowerLimits is not { } lowers || workout.ZoneUpperLimits is not { } uppers)
        {
            return [];
        }

        var longest = Math.Max(1, minutes.Max());
        return [.. Enumerable.Range(0, Workout.Zones).Reverse().Select(i => new ZoneRow(i + 1, lowers[i], uppers[i], minutes[i], (int)Math.Round(100.0 * minutes[i] / longest, MidpointRounding.AwayFromZero)))];
    }

    private static string Describe(string span, Workout workout, short? maximum, string peakAt, IStringLocalizer text)
    {
        var said = new List<string>();
        if (workout.AverageHeartRate is { } average)
        {
            said.Add(text["Watch.Chart.Average", average]);
        }

        if (maximum is { } max)
        {
            said.Add(text["Watch.Chart.Max", max, peakAt]);
        }

        var described = said.Count > 0 ? text["Watch.Chart.Said", span, string.Join(", ", said)].Value : span + ".";
        return workout.ZoneLowerLimits is null ? described : described + " " + text["Watch.Chart.Zones"];
    }
}

/// <summary>
/// The time per zone of a linked workout on a session's card (#901): one stacked bar of the zones, zone 1 first, and
/// its legend « Z1 13′ Z2 21′ … »; a zone at 0′ is left out of both. Null without the zones, or when they all round to 0′.
/// </summary>
internal sealed record ZoneStack(IReadOnlyList<(int Number, int Minutes)> Zones)
{
    public int Total => Zones.Sum(z => z.Minutes);

    public static ZoneStack? Of(Workout workout) =>
        CardioDose.ZoneMinutes(workout.ZoneSeconds) is { } minutes && minutes.Any(m => m > 0)
            ? new([.. minutes.Select((m, i) => (i + 1, m)).Where(z => z.m > 0)])
            : null;

    /// <summary>« Temps par zone : Z1 13 min, Z2 21 min, … », the bar's accessible name.</summary>
    public string Label(IStringLocalizer text) =>
        text["Watch.Stack.Label", string.Join(", ", Zones.Select(z => text["Watch.Stack.Zone", z.Number, z.Minutes].Value))];
}
