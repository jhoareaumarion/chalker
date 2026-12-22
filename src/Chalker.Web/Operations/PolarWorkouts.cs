using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>
/// Draws an archived Polar exercise (#877) into a <see cref="Workout"/> (#898, ADR 0061 sections 1 and 2). The exercise is
/// AccessLink's, passed through by Open Wearables 0.11.0 as Polar gives it. What Open Wearables' common model also gives
/// (its workout type, start, duration, heart rate, distance) is read first; the zones, the heart rate samples and the RR
/// intervals, which only the pass-through gives, are read apart, and an exercise without them still gives a workout.
/// A field missing or of the wrong shape is left out, never a failure: only an exercise without a start or a duration
/// gives no workout.
/// </summary>
internal static class PolarWorkouts
{
    /// <summary>AccessLink's sample type of the heart rate, in bpm.</summary>
    public const string HeartRateSamples = "0";

    /// <summary>AccessLink's sample type of the RR intervals, in ms: recorded only with a chest strap.</summary>
    public const string RrIntervalSamples = "11";

    /// <summary>The workout of an archived Polar exercise; null when it has no duration or is not JSON.</summary>
    public static Workout? Draw(WearableRecord record)
    {
        JsonObject? exercise;
        try
        {
            exercise = JsonNode.Parse(record.Data) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }

        if (exercise is null || Duration(Text(exercise, "duration")) is not { } duration)
        {
            return null;
        }

        var heartRate = exercise["heart_rate"] as JsonObject;
        var distance = Number(exercise["distance"]);
        var workout = Workout.Receive(
            record.Provider,
            record.SourceId,
            Sport(Text(exercise, "sport"), Text(exercise, "detailed_sport_info")),
            record.StartsAt,
            (int)Math.Round(duration.TotalSeconds),
            Whole(Number(heartRate?["average"])),
            Whole(Number(heartRate?["maximum"])),
            Whole(distance));

        // The pass-through, apart. AccessLink numbers the zones from 0 (zone 1 is index 0); Chalker's are 1 to 5 (#935).
        if (exercise["heart_rate_zones"] is JsonArray zones)
        {
            workout.SetZones([.. zones.OfType<JsonObject>().Select(z => (
                Whole(Number(z["index"])) is { } index ? index + 1 : 0,
                Whole(Number(Either(z, "lower-limit", "lower_limit"))),
                Whole(Number(Either(z, "upper-limit", "upper_limit"))),
                Duration(Either(z, "in-zone", "in_zone") is JsonValue v && v.TryGetValue<string>(out var t) ? t : null) is { } inZone ? (int?)Math.Round(inZone.TotalSeconds) : null))]);
        }

        var samples = (exercise["samples"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (samples.FirstOrDefault(s => Type(s) == HeartRateSamples) is { } beats)
        {
            workout.SetHeartRate(Values(beats), Whole(Number(Either(beats, "recording-rate", "recording_rate"))) ?? 0);
        }

        // Only a chest strap records RR intervals. Without them the source stays unknown: #861 is to confirm that their
        // absence means the wrist, and #904 lets the athlete say.
        if (samples.Any(s => Type(s) == RrIntervalSamples && Values(s).Any(v => v is > 0)))
        {
            workout.SetHeartRateSource(Workout.Chest);
        }

        return workout;
    }

    /// <summary>Open Wearables' workout type for Polar's sport and detail, as Open Wearables 0.11.0 maps them.</summary>
    public static string Sport(string? sport, string? detail)
    {
        if (sport is null)
        {
            return "other";
        }

        return detail is not null && Types.TryGetValue((sport, detail), out var detailed) ? detailed
            : Types.TryGetValue((sport, null), out var general) ? general
            : "other";
    }

    /// <summary>
    /// <c>backend/app/constants/workout_types/polar.py</c> of Open Wearables 0.11.0: (sport, detailed sport info) to
    /// its type; a sport alone when the detail is not listed; <c>other</c> when neither is.
    /// </summary>
    private static readonly Dictionary<(string Sport, string? Detail), string> Types = new()
    {
        [("RUNNING", null)] = "running",
        [("RUNNING", "RUNNING_ROAD")] = "running",
        [("RUNNING", "RUNNING_TRAIL")] = "trail_running",
        [("RUNNING", "RUNNING_TREADMILL")] = "treadmill",
        [("CYCLING", null)] = "cycling",
        [("CYCLING", "CYCLING_ROAD")] = "cycling",
        [("CYCLING", "CYCLING_MOUNTAIN")] = "mountain_biking",
        [("CYCLING", "CYCLING_INDOOR")] = "indoor_cycling",
        [("CYCLING", "INDOOR_CYCLING")] = "indoor_cycling",
        [("OTHER", "CYCLING_MOUNTAIN_BIKE")] = "mountain_biking",
        [("OTHER", "CYCLING_CYCLOCROSS")] = "cyclocross",
        [("SWIMMING", null)] = "swimming",
        [("SWIMMING", "SWIMMING_POOL")] = "pool_swimming",
        [("SWIMMING", "SWIMMING_OPEN_WATER")] = "open_water_swimming",
        [("OTHER", "AQUATICS_SWIMMING")] = "swimming",
        [("WALKING", null)] = "walking",
        [("OTHER", "WALKING")] = "walking",
        [("OTHER", "WALKING_NORDIC")] = "walking",
        [("OTHER", "HIKING")] = "hiking",
        [("OTHER", "MOUNTAINEERING")] = "mountaineering",
        [("OTHER", "WINTERSPORTS_CROSS_COUNTRY_SKIING")] = "cross_country_skiing",
        [("OTHER", "WINTERSPORTS_ALPINE_SKIING")] = "alpine_skiing",
        [("OTHER", "WINTERSPORTS_BACKCOUNTRY_SKIING")] = "backcountry_skiing",
        [("OTHER", "WINTERSPORTS_DOWNHILL_SKIING")] = "alpine_skiing",
        [("OTHER", "WINTERSPORTS_SNOWBOARDING")] = "snowboarding",
        [("OTHER", "WINTERSPORTS_SNOWSHOEING")] = "snowshoeing",
        [("OTHER", "WINTERSPORTS_ICE_SKATING")] = "ice_skating",
        [("STRENGTH_TRAINING", null)] = "strength_training",
        [("OTHER", "FITNESS_CARDIO")] = "cardio_training",
        [("OTHER", "JUMP_ROPE")] = "cardio_training",
        [("OTHER", "FITNESS_ELLIPTICAL")] = "elliptical",
        [("OTHER", "FITNESS_INDOOR_ROWING")] = "rowing_machine",
        [("OTHER", "FITNESS_STAIR_CLIMBING")] = "stair_climbing",
        [("OTHER", "WATERSPORTS_ROWING")] = "rowing",
        [("OTHER", "WATERSPORTS_KAYAKING")] = "kayaking",
        [("OTHER", "WATERSPORTS_CANOEING")] = "canoeing",
        [("OTHER", "WATERSPORTS_STAND_UP_PADDLING")] = "stand_up_paddleboarding",
        [("OTHER", "WATERSPORTS_SURFING")] = "surfing",
        [("OTHER", "WATERSPORTS_KITESURFING")] = "kitesurfing",
        [("OTHER", "WATERSPORTS_WINDSURFING")] = "windsurfing",
        [("OTHER", "WATERSPORTS_SAILING")] = "sailing",
        [("OTHER", "WATERSPORTS_WATERSKI")] = "water_skiing",
        [("BASKETBALL", null)] = "basketball",
        [("SOCCER", null)] = "soccer",
        [("OTHER", "TEAMSPORTS_SOCCER")] = "soccer",
        [("OTHER", "TEAMSPORTS_FOOTBALL")] = "football",
        [("OTHER", "TEAMSPORTS_AMERICAN_FOOTBALL")] = "american_football",
        [("OTHER", "TEAMSPORTS_BASEBALL")] = "baseball",
        [("OTHER", "TEAMSPORTS_BASKETBALL")] = "basketball",
        [("OTHER", "TEAMSPORTS_VOLLEYBALL")] = "volleyball",
        [("OTHER", "TEAMSPORTS_HANDBALL")] = "handball",
        [("OTHER", "TEAMSPORTS_RUGBY")] = "rugby",
        [("OTHER", "TEAMSPORTS_HOCKEY")] = "hockey",
        [("OTHER", "TEAMSPORTS_FLOORBALL")] = "floorball",
        [("TENNIS", null)] = "tennis",
        [("OTHER", "RACKET_SPORTS_TENNIS")] = "tennis",
        [("OTHER", "RACKET_SPORTS_BADMINTON")] = "badminton",
        [("OTHER", "RACKET_SPORTS_SQUASH")] = "squash",
        [("OTHER", "RACKET_SPORTS_TABLE_TENNIS")] = "table_tennis",
        [("OTHER", "RACKET_SPORTS_PADEL")] = "padel",
        [("OTHER", "FITNESS_YOGA")] = "yoga",
        [("OTHER", "FITNESS_PILATES")] = "pilates",
        [("OTHER", "FITNESS_STRETCHING")] = "stretching",
        [("OTHER", "COMBAT_SPORTS_BOXING")] = "boxing",
        [("OTHER", "COMBAT_SPORTS_MARTIAL_ARTS")] = "martial_arts",
        [("OTHER", "KICKBOXING_MARTIAL_ARTS")] = "boxing",
        [("OTHER", "OUTDOOR_CLIMBING")] = "rock_climbing",
        [("OTHER", "INDOOR_CLIMBING")] = "indoor_climbing",
        [("OTHER", "ORIENTEERING")] = "orienteering",
        [("OTHER", "GOLF")] = "golf",
        [("OTHER", "INLINE_SKATING")] = "inline_skating",
        [("OTHER", "SKATEBOARDING")] = "skateboarding",
        [("OTHER", "HORSEBACK_RIDING")] = "horseback_riding",
        [("MULTISPORT", null)] = "multisport",
        [("OTHER", "TRIATHLON")] = "triathlon",
        [("OTHER", "MOTORSPORTS")] = "motorcycling",
        [("OTHER", "DANCE")] = "dance",
        [("OTHER", null)] = "generic",
    };

    /// <summary>The values of a sample, comma-separated; one that is not a number is null.</summary>
    private static List<int?> Values(JsonObject sample) =>
        sample["data"] is JsonValue value && value.TryGetValue<string>(out var data)
            ? [.. data.Split(',').Select(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? (int?)Math.Round(n) : null)]
            : [];

    private static string? Type(JsonObject sample) => Either(sample, "sample-type", "sample_type") switch
    {
        JsonValue v when v.TryGetValue<string>(out var text) => text,
        JsonValue v when v.TryGetValue<int>(out var number) => number.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    /// <summary>AccessLink writes the keys of zones and samples with hyphens; underscores are read too.</summary>
    private static JsonNode? Either(JsonObject row, string name, string other) => row[name] ?? row[other];

    /// <summary>An ISO 8601 duration (<c>PT52M</c>); null when it is not one or is negative.</summary>
    private static TimeSpan? Duration(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        try
        {
            var span = XmlConvert.ToTimeSpan(text);
            return span >= TimeSpan.Zero ? span : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static double? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<double>(out var number) && double.IsFinite(number) ? number : null;

    private static int? Whole(double? number) => number is { } n && Math.Abs(n) < int.MaxValue ? (int)Math.Round(n) : null;

    private static string? Text(JsonObject row, string name) =>
        row[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
