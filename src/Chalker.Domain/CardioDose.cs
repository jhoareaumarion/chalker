namespace Chalker.Domain;

/// <summary>
/// Edwards' TRIMP, « dose cardio » (#901, ADR 0061 section 3): the minutes in each heart rate zone times its number,
/// 1 to 5, summed. It uses the zones as the watch gives them, is shown beside the session load and never in its place,
/// and is worked out on each view, never stored.
/// </summary>
public static class CardioDose
{
    /// <summary>
    /// The whole minutes in each zone, rounded to the nearest, zone 1 first: the figures shown, and the ones multiplied,
    /// as for the session load. Null without the five zones.
    /// </summary>
    public static int[]? ZoneMinutes(IReadOnlyList<int>? zoneSeconds) =>
        zoneSeconds is { Count: Workout.Zones } && zoneSeconds.All(s => s >= 0)
            ? [.. zoneSeconds.Select(s => (int)Math.Round(s / 60.0, MidpointRounding.AwayFromZero))]
            : null;

    /// <summary>Σ minutes in zone <i>i</i> × <i>i</i>; null without the five zones.</summary>
    public static int? Of(IReadOnlyList<int>? zoneSeconds) =>
        ZoneMinutes(zoneSeconds) is { } minutes ? minutes.Select((m, i) => m * (i + 1)).Sum() : null;
}
