using System.Text.Json;
using System.Text.Json.Nodes;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>
/// Garmin's workouts (#982, ADR 0062 sections 1 to 3), read from Open Wearables' common model: Garmin has no pass-through.
/// <see cref="Keep"/> takes only what Chalker uses, so that calories, steps or a position are never archived;
/// <see cref="Draw"/> makes a <see cref="Workout"/> of it. A field missing or of the wrong shape is left out, never a
/// failure: only a workout without a duration gives none. There is no heart rate graph, and the sensor is unknown.
/// </summary>
internal static class GarminWorkouts
{
    private static readonly string[] Kept = ["id", "type", "start_time", "end_time", "zone_offset", "duration_seconds", "distance_meters", "avg_heart_rate_bpm", "max_heart_rate_bpm", "hr_zones"];

    private static readonly string[] KeptOfNight = ["id", "start_time", "end_time", "zone_offset", "duration_seconds", "is_nap"];

    /// <summary>What is archived of a workout as Open Wearables gives it: the values Chalker uses, and the watch.</summary>
    public static JsonObject Keep(JsonObject workout) => Take(workout, Kept);

    /// <summary>What is archived of a night: no sleep stages and no efficiency, which Chalker does not read.</summary>
    public static JsonObject KeepNight(JsonObject sleep) => Take(sleep, KeptOfNight);

    public static Workout? Draw(WearableRecord record)
    {
        JsonObject? data;
        try
        {
            data = JsonNode.Parse(record.Data) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }

        if (data is null || Whole(data["duration_seconds"]) is not { } duration || duration < 0)
        {
            return null;
        }

        var workout = Workout.Receive(
            record.Provider,
            record.SourceId,
            Text(data["type"]) is { Length: > 0 } type && type != "unknown" ? type : "other",
            record.StartsAt,
            duration,
            Whole(data["avg_heart_rate_bpm"]),
            Whole(data["max_heart_rate_bpm"]),
            Whole(data["distance_meters"]));
        workout.SetDevice(Device(Text((data["source"] as JsonObject)?["device"])));
        workout.SetZones(Zones(data["hr_zones"] as JsonObject));
        return workout;
    }

    /// <summary>
    /// The five zones, or none. Open Wearables 0.11.0 numbers them from 0 with their upper limit only
    /// (<c>fit_parser.py</c>): 0 is the time below zone 1, which counts nowhere, then come zones 1 to 5, and 6 is the time
    /// above the last limit, still zone 5. Without a limit of its own, zone 5 ends at the athlete's maximum. Any other shape
    /// gives none rather than shifted ones (#935): so do five entries only, which could be zones 0 to 4 or 1 to 5. To be
    /// confirmed on a real watch (#951).
    /// </summary>
    private static List<(int Index, int? Lower, int? Upper, int? Seconds)> Zones(JsonObject? given)
    {
        var rows = (given?["zones"] as JsonArray)?.OfType<JsonObject>().Select(z => (Zone: Whole(z["zone"]), Seconds: Whole(z["seconds"]), Upper: Whole(z["max_bpm"]))).OrderBy(z => z.Zone).ToList() ?? [];
        if (rows.Count is not (Workout.Zones + 1 or Workout.Zones + 2) || rows.Where((z, i) => z.Zone != i || z.Seconds is not >= 0).Any())
        {
            return [];
        }

        var above = 0;
        if (rows.Count == Workout.Zones + 2)
        {
            if (rows[^1].Upper is not null || rows[Workout.Zones].Upper is null)
            {
                return [];
            }

            above = rows[^1].Seconds!.Value;
        }

        var limits = rows.Take(Workout.Zones + 1).Select(z => z.Upper).ToList();
        limits[Workout.Zones] ??= Whole(given!["max_hr"]);
        for (var i = 1; i < limits.Count; i++)
        {
            if (limits[i - 1] is not { } lower || limits[i] is not { } upper || upper <= lower)
            {
                return [];
            }
        }

        return [.. Enumerable.Range(1, Workout.Zones).Select(i => (i, limits[i - 1], limits[i], (int?)(rows[i].Seconds!.Value + (i == Workout.Zones ? above : 0))))];
    }

    /// <summary>The model without the brand, which Chalker writes before it: « Forerunner 265 »; null when unknown.</summary>
    private static string? Device(string? name)
    {
        var model = name?.Trim() ?? "";
        if (model.StartsWith("garmin", StringComparison.OrdinalIgnoreCase) && (model.Length == 6 || model[6] == ' '))
        {
            model = model[6..].Trim();
        }

        return model.Length == 0 || model.Equals("unknown", StringComparison.OrdinalIgnoreCase) ? null : model;
    }

    private static JsonObject Take(JsonObject row, string[] names)
    {
        var kept = new JsonObject();
        foreach (var name in names)
        {
            if (row[name] is { } value)
            {
                kept[name] = value.DeepClone();
            }
        }

        if (Text((row["source"] as JsonObject)?["device"]) is { } device)
        {
            kept["source"] = new JsonObject { ["device"] = device };
        }

        return kept;
    }

    private static int? Whole(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<double>(out var n) && double.IsFinite(n) && Math.Abs(n) < int.MaxValue ? (int)Math.Round(n) : null;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
