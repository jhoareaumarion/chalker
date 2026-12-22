using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Operations;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A watch's workout as the pages show it (#902): its times in the athlete's zone (ADR 0043), its whole minutes, its sport
/// in French, its provider's name and its source line, which adds the watch's model (ADR 0062 section 6).
/// </summary>
internal sealed record WorkoutView(Guid Id, string Provider, DateTime Start, DateTime End, int Minutes, string Sport, string SportKey, short? AverageHeartRate, int? DistanceMeters, bool IsCardio, string Source)
{
    private const string SportPrefix = "Watch.Sport.";

    /// <summary>The sports that have a French name; another one is « Autre sport ».</summary>
    private static HashSet<string>? _named;

    public DateOnly Day => DateOnly.FromDateTime(Start);

    /// <summary>« 18 h 05 », in a sentence.</summary>
    public string SpokenTime(IStringLocalizer text) => Start.ToString(text["Watch.Time"], CultureInfo.CurrentCulture);

    /// <summary>« 18:05 », in a list.</summary>
    public string Time => Start.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>« 5,8 km », null without a distance.</summary>
    public string? Distance => DistanceMeters is > 0 and { } meters ? (meters / 1000m).ToString("0.0", CultureInfo.CurrentCulture) + " km" : null;

    public static WorkoutView Of(Workout workout, TimeZoneInfo zone, IStringLocalizer text)
    {
        var start = TimeZoneInfo.ConvertTime(workout.StartsAt, zone).DateTime;
        var end = TimeZoneInfo.ConvertTime(workout.EndsAt, zone).DateTime;
        return new(
            workout.Id,
            WearableApp.Find(workout.Provider)?.Name ?? workout.Provider,
            start,
            end,
            (int)Math.Round(workout.DurationSeconds / 60.0, MidpointRounding.AwayFromZero),
            SportName(workout.Sport, text),
            workout.Sport,
            workout.AverageHeartRate,
            workout.DistanceMeters,
            workout.IsCardio,
            ConnectedWatches.Source(workout.Provider, workout.Device));
    }

    /// <summary>The French name of one of Open Wearables' types, « Autre sport » for one Chalker has no name for.</summary>
    public static string SportName(string sport, IStringLocalizer text)
    {
        _named ??= text.GetAllStrings(true).Select(s => s.Name).Where(n => n.StartsWith(SportPrefix, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        return text[_named.Contains(SportPrefix + sport) ? SportPrefix + sport : SportPrefix + "other"];
    }
}
