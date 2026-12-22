using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>
/// Draws archived nights (#877) into <see cref="Night"/> (#907, ADR 0061 sections 2 and 5). It reads Open Wearables'
/// common model only: a sleep session (<c>start_time</c>, <c>end_time</c>, <c>duration_seconds</c>, <c>is_nap</c>) and the
/// timeseries around it (<c>heart_rate</c>, <c>heart_rate_variability_rmssd</c>), and the recovery score of its day
/// (<c>components.heart_rate_variability_avg</c> and <c>heart_rate_avg</c>, #955), whose values stand in when the series
/// give none: Open Wearables holds no RMSSD series for Polar, only its Nightly Recharge. A field
/// missing or of the wrong shape is left out, never a failure: only a session without a start and an end, or a nap,
/// gives no night. Two sessions that end on the same day are one night: the sleep is the sum of their durations, from
/// the first start to the last end, and the means are taken over both periods.
/// </summary>
internal static class NightDrawing
{
    /// <summary>One sleep session of the archive, read.</summary>
    /// <param name="ScoreRmssd">The RMSSD of the recovery score of its day; null without one.</param>
    /// <param name="ScoreHeartRate">The heart rate of the recovery score of its day; null without one.</param>
    internal sealed record Session(string SourceId, DateTimeOffset Start, DateTimeOffset End, int DurationSeconds, List<double> Rmssd, List<double> HeartRate, double? ScoreRmssd = null, double? ScoreHeartRate = null);

    /// <summary>The session of an archived night; null for a nap, a night without a start or an end, or data that is not a JSON object.</summary>
    public static Session? Read(WearableRecord record)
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

        if (data?["sleep"] is not JsonObject sleep
            || (sleep["is_nap"] is JsonValue nap && nap.TryGetValue<bool>(out var isNap) && isNap)
            || Instant(sleep, "start_time") is not { } start || Instant(sleep, "end_time") is not { } end || end < start)
        {
            return null;
        }

        var duration = sleep["duration_seconds"] is JsonValue seconds && seconds.TryGetValue<double>(out var s) && double.IsFinite(s) && s >= 0 && s <= 2 * 86400
            ? (int)Math.Round(s)
            : (int)Math.Round((end - start).TotalSeconds);
        var rmssd = new List<double>();
        var heartRate = new List<double>();
        foreach (var sample in (data["series"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            if (Instant(sample, "timestamp") is not { } at || at < start || at > end
                || sample["value"] is not JsonValue v || !v.TryGetValue<double>(out var value) || !double.IsFinite(value))
            {
                continue;
            }

            switch (Text(sample, "type"))
            {
                case "heart_rate_variability_rmssd" when value > 0:
                    rmssd.Add(value);
                    break;
                case "heart_rate" when value is >= Workout.MinHeartRate and <= Workout.MaxHeartRate:
                    heartRate.Add(value);
                    break;
            }
        }

        var components = (data["recovery"] as JsonObject)?["components"] as JsonObject;
        return new(record.SourceId, start, end, duration, rmssd, heartRate, Component(components, "heart_rate_variability_avg"), Component(components, "heart_rate_avg"));
    }

    /// <summary>The day the athlete woke up, in their zone.</summary>
    public static DateOnly WakeDate(Session session, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(session.End, zone).DateTime);

    /// <summary>
    /// The night of the sessions that end the same day (at least one): the means of the series, or else the recovery
    /// score of the day, which the sessions of a split night share.
    /// </summary>
    public static Night Draw(string provider, DateOnly wakeDate, IReadOnlyCollection<Session> sessions)
    {
        var rmssd = sessions.SelectMany(s => s.Rmssd).ToList();
        var heartRate = sessions.SelectMany(s => s.HeartRate).ToList();
        return Night.Draw(
            provider,
            wakeDate,
            [.. sessions.Select(s => s.SourceId)],
            sessions.Min(s => s.Start),
            sessions.Max(s => s.End),
            sessions.Sum(s => s.DurationSeconds),
            rmssd.Count > 0 ? rmssd.Average() : sessions.Select(s => s.ScoreRmssd).FirstOrDefault(v => v is not null),
            heartRate.Count > 0 ? heartRate.Average() : sessions.Select(s => s.ScoreHeartRate).FirstOrDefault(v => v is not null));
    }

    /// <summary>The <c>value</c> of a component of a score; null when absent, not a number or not positive.</summary>
    private static double? Component(JsonObject? components, string name) =>
        components?[name] is JsonObject component && component["value"] is JsonValue v && v.TryGetValue<double>(out var value) && double.IsFinite(value) && value > 0
            ? value
            : null;

    private static DateTimeOffset? Instant(JsonObject row, string name) =>
        DateTimeOffset.TryParse(Text(row, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;

    private static string? Text(JsonObject row, string name) =>
        row[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
