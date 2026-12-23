using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Operations;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// From the sleep sessions of a watch to a night: <see cref="NightDrawing"/>. The site reads them in the common model of
/// Open Wearables, written here from what the app gives to the rule: reading a provider is another rule of the app.
/// </summary>
internal sealed class SleepSessions : Subject
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 23, 10, 0, TimeSpan.FromHours(1));

    protected override IEnumerable<Case> Cases()
    {
        var night = new Sleep("a", Start, Start.AddHours(8), false, 27000, [At(60, 61.25), At(120, 58.5), At(180, 0.1)], [At(60, 52), At(120, 50), At(180, 54.5)], 70, 48);
        yield return Of("A night", night);
        yield return Of("A nap", night with { IsNap = true });
        yield return Of("It ends when it starts", night with { End = Start });
        yield return Of("It ends before it starts", night with { End = Start.AddSeconds(-1) });
        foreach (var duration in new double?[] { null, 0, -1, 172800, 172801, 27000.5, 27001.5, 27000.49 })
        {
            yield return Of($"A duration of {duration?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}", night with { DurationSeconds = duration });
        }

        yield return Of("No duration, its span on a half", night with { DurationSeconds = null, End = Start.AddMilliseconds(27000500) });
        yield return Of("No duration, its span on the half after", night with { DurationSeconds = null, End = Start.AddMilliseconds(27001500) });
        yield return Of("Samples at its limits and out of them", night with { Rmssd = [At(-0.01, 10), At(0, 20), At(480, 30), At(480.01, 40)], HeartRate = [At(-0.01, 60), At(0, 70), At(480, 80), At(480.01, 90)] });
        yield return Of("Values that are not plausible", night with { Rmssd = [At(1, 0), At(2, -5), At(3, 44)], HeartRate = [At(1, 19.9), At(2, 20), At(3, 250), At(4, 250.1)] });
        yield return Of("No sample: the values of the whole night", night with { Rmssd = [], HeartRate = [] });
        yield return Of("No sample, and values of 0 or less", night with { Rmssd = [], HeartRate = [], ScoreRmssd = 0, ScoreHeartRate = -1 });
        yield return Of("Nothing but the times", night with { Rmssd = [], HeartRate = [], ScoreRmssd = null, ScoreHeartRate = null });
        yield return Of("A split night, the second part given first", night with { SourceId = "b", Start = Start.AddHours(9), End = Start.AddHours(10), DurationSeconds = 3000, Rmssd = [At(560, 90)], HeartRate = [] }, night);
        yield return Of("A split night without samples, a value in the second part only", night with { Rmssd = [], HeartRate = [], ScoreRmssd = null, ScoreHeartRate = null }, night with { SourceId = "b", Rmssd = [], HeartRate = [] });
        yield return Of("A split night, the second part given last", night, night with { SourceId = "b", Start = Start.AddHours(9), End = Start.AddHours(10), DurationSeconds = 3000 });
        yield return Of("A split night without samples, values of 0 in the first part", night with { Rmssd = [], HeartRate = [], ScoreRmssd = 0, ScoreHeartRate = 0 }, night with { SourceId = "b", Rmssd = [], HeartRate = [] });
        yield return Of("In Auckland, it ends the same day", "Pacific/Auckland", night);
        yield return Of("It ends just before midnight", night with { End = new(2026, 12, 15, 22, 59, 59, TimeSpan.Zero) });
        yield return Of("It ends at midnight", night with { End = new(2026, 12, 15, 23, 0, 0, TimeSpan.Zero) });
    }

    private sealed record Sample(DateTimeOffset At, double Value);

    private sealed record Sleep(string SourceId, DateTimeOffset Start, DateTimeOffset End, bool IsNap, double? DurationSeconds, Sample[] Rmssd, Sample[] HeartRate, double? ScoreRmssd, double? ScoreHeartRate);

    private static Sample At(double minutes, double value) => new(Start.AddMinutes(minutes), value);

    private static Case Of(string name, params Sleep[] sleeps) => Of(name, "Europe/Paris", sleeps);

    private static Case Of(string name, string zone, params Sleep[] sleeps) => new(name, new { sleeps, zone }, () =>
    {
        var sessions = sleeps.Select(s => NightDrawing.Read(Record(s))).OfType<NightDrawing.Session>().ToList();
        if (sessions.Count == 0)
        {
            return null;
        }

        var wakeDate = NightDrawing.WakeDate(sessions[0], TimeZoneInfo.FindSystemTimeZoneById(zone));
        return NightDrawing.Draw("polar", wakeDate, sessions);
    });

    private static WearableRecord Record(Sleep sleep)
    {
        var data = new
        {
            sleep = new { start_time = sleep.Start, end_time = sleep.End, duration_seconds = sleep.DurationSeconds, is_nap = sleep.IsNap },
            series = sleep.Rmssd.Select(s => new { timestamp = s.At, type = "heart_rate_variability_rmssd", value = s.Value })
                .Concat(sleep.HeartRate.Select(s => new { timestamp = s.At, type = "heart_rate", value = s.Value })),
            recovery = new { components = new { heart_rate_variability_avg = new { value = sleep.ScoreRmssd }, heart_rate_avg = new { value = sleep.ScoreHeartRate } } },
        };
        return WearableRecord.Receive("polar", WearableRecord.Night, sleep.SourceId, sleep.Start, JsonSerializer.Serialize(data), MadeUp.Created);
    }
}
