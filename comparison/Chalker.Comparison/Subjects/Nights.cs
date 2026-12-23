using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>A night drawn, then drawn again over another one: <see cref="Night"/>.</summary>
internal sealed class Nights : Subject
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 23, 10, 0, TimeSpan.FromHours(1));

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A night", ["a"], 27000, 61.25, 52.5);
        yield return Of("A split night, its sources in the order of their texts", ["b", "a", "B", "é"], 27000, 61.25, 52.5);
        yield return Of("Without values", [], 0, null, null);
        yield return Of("Values below 0", ["a"], -1, -0.5, -52);
        yield return Of("Values of 0", ["a"], 0, 0, 0);
        yield return Of("The lowest heart rate", ["a"], 1, 0.001, 20);
        yield return Of("The highest heart rate", ["a"], 1, 999, 250);
        yield return Of("A heart rate just too low", ["a"], 1, 60, 19.999);
        yield return Of("A heart rate just too high", ["a"], 1, 60, 250.001);
    }

    private static Case Of(string name, string[] sourceIds, int durationSeconds, double? meanRmssd, double? meanHeartRate)
    {
        var (startsAt, endsAt) = (Start, Start.AddMinutes(487.5));
        var night = Night.Draw("garmin", new(2026, 12, 15), ["z"], Start.AddHours(-1), Start.AddHours(2), 7000, 40, 60);
        return new(name, new { night, provider = "polar", wakeDate = new DateOnly(2026, 12, 15), sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate }, () =>
        {
            night.Redraw(sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate);
            return new { drawn = Night.Draw("polar", new(2026, 12, 15), sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate), redrawn = night };
        });
    }
}

/// <summary>Nights for the subjects about them. Their ids are random: no rule reads them.</summary>
internal static class MadeUpNights
{
    /// <summary>A Tuesday.</summary>
    public static readonly DateOnly Today = new(2026, 12, 22);

    private static readonly double[] Rmssds = [62.4, 55.1, 71.8, 58.3, 66.0, 49.7, 60.9, 68.2, 53.6];

    private static readonly double[] HeartRates = [51.5, 53.25, 50.0, 54.75, 52.125];

    private static readonly int[] Bedtimes = [-35, 10, -70, 25, -15, 0, 40]; // in minutes from midnight

    private static readonly int[] Minutes = [452, 431, 478, 405, 467, 440];

    /// <summary>
    /// A night like the others of <paramref name="daysAgo"/>, a little different each day: a bedtime around midnight in
    /// Paris, about 7 h 30 of sleep, an RMSSD of about 60 ms and a heart rate of about 52.
    /// </summary>
    public static Night Usual(int daysAgo, string provider = "polar") =>
        Of(daysAgo, Rmssds[Index(daysAgo, Rmssds)], HeartRates[Index(daysAgo, HeartRates)], Minutes[Index(daysAgo, Minutes)] * 60, provider);

    public static Night Of(int daysAgo, double? rmssd, double? heartRate = 52, int seconds = 27000, string provider = "polar", int? bedtime = null)
    {
        var wake = Today.AddDays(-daysAgo);
        var start = new DateTimeOffset(wake.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(1)).AddMinutes(bedtime ?? Bedtimes[Index(daysAgo, Bedtimes)]);
        return Night.Draw(provider, wake, ["s"], start, start.AddSeconds(Math.Max(seconds, 0) + 930), seconds, rmssd, heartRate);
    }

    public static IEnumerable<Night> Days(int from, int count, Func<int, Night>? night = null) =>
        Enumerable.Range(from, count).Select(night ?? (i => Usual(i)));

    private static int Index<T>(int daysAgo, T[] values) => ((daysAgo % values.Length) + values.Length) % values.Length;
}
