using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The heart rate of a workout: <see cref="HeartRateChart"/>.</summary>
internal sealed class HeartRateDrawings : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A minute, a single value", [120], 60);
        yield return Of("No duration, a single value", [120], 0);
        yield return Of("A flat heart rate has 40 beats at least", [120, 120, 120], 15);
        yield return Of("Its maximum comes twice: the first one", [100, 150, 120, 150, 110], 25);
        yield return Of("Missing values break the line, one alone has none", [100, 110, null, 120, null, null, 130, 135, 131], 45);
        yield return Of("From 90 to 170, by 20", [90, 170], 600);
        yield return Of("From 90 to 180, by 40", [90, 171], 600);
        yield return Of("From 95 to 95.5, on whole tens", [95, 100], 600);
        yield return Of("With its zones, wider than the values", Beats(624), 3120, zones: true);
        yield return Of("With its zones, narrower than the values", [60, 200, 140], 3120, zones: true);
        yield return Of("The samples go further than the workout", Beats(100), 300);

        // At most six times: every minute until 6 minutes, then 2...
        foreach (var seconds in new[] { 359, 360, 719, 720, 1799, 1800, 3599, 3600, 5399, 5400, 7199, 7200, 10800, 21600, 43200, 86400 })
        {
            yield return Of($"Times of a workout of {seconds} s", [100, 110], seconds);
        }

        // 240 points at most: the mean of a few steps.
        foreach (var steps in new[] { 240, 241, 480, 481 })
        {
            yield return Of($"{steps} steps", Beats(steps), steps * 5);
        }

        yield return Of("Groups with missing values, and one without any", [.. Beats(300).Select((bpm, i) => i is 0 or (>= 100 and < 104) or 201 ? null : bpm)], 1500);
        yield return Of("In New York, across the change of clocks", [100, 110], 7200, zone: "America/New_York", start: new(2026, 11, 1, 5, 10, 30, TimeSpan.Zero));
    }

    private static short?[] Beats(int count) => [.. Enumerable.Range(0, count).Select(i => (short?)(110 + (i * 7 % 60)))];

    private static Case Of(string name, short?[] steps, int seconds, bool zones = false, string zone = "Europe/Paris", DateTimeOffset? start = null)
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "running", start ?? MadeUpWorkouts.Start, seconds, null, null, null);
        if (zones)
        {
            workout.SetZones([(1, 93, 111, 480), (2, 111, 130, 600), (3, 130, 148, 900), (4, 148, 167, 650), (5, 167, 185, 492)]);
        }

        workout.SetHeartRate([.. steps.Select(s => (int?)s)], Workout.HeartRateStepSeconds);
        return new(name, new { workout, zone }, () => Drawing.Of(HeartRateChart.Render(workout, TimeZoneInfo.FindSystemTimeZoneById(zone), at => $"Peak at {at}", at => $"Maximum at {at}")));
    }
}
