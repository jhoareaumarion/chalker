using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Resources;

namespace Chalker.Comparison.Subjects;

/// <summary>What the page of a session shows of its workout: <see cref="WatchBlock"/>, <see cref="WorkoutView"/> and <see cref="ZoneStack"/>.</summary>
internal sealed class WatchBlocks : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A strength workout with everything", MadeUpWorkouts.Full());
        yield return Of("In New York", MadeUpWorkouts.Full(), zone: "America/New_York");
        yield return Of("Measured at the wrist, by the choice of the athlete", MadeUpWorkouts.Full(), sensor: "wrist");
        yield return Of("Measured at the chest, by the choice of the athlete", Made(), sensor: "chest");
        yield return Of("Nothing but a duration", Made(average: null, maximum: null));
        yield return Of("A maximum without an average", Made(average: null));
        yield return Of("A maximum at the wrist without an average", Made(average: null), sensor: "wrist");
        yield return Of("Past midnight", Made(start: new(2026, 12, 15, 23, 50, 40, TimeSpan.FromHours(1))));

        foreach (var sport in new[] { "running", "cycling", "rowing", "swimming", "strength_training" })
        {
            yield return Of($"5830 m, {sport}", Made(sport, 1883, 5830));
        }

        // Half a second, a tenth on a half, then a minute more.
        yield return Of("A pace of 5:22.5 the kilometre", Made("running", 645, 2000));
        yield return Of("A pace of 4:59.5 the kilometre", Made("running", 599, 2000));
        yield return Of("A pace of 5:09 the kilometre", Made("running", 309, 1000));
        yield return Of("28.25 km an hour", Made("cycling", 3600, 28250));
        yield return Of("0.15 km an hour, which no double holds", Made("cycling", 3600, 150));
        yield return Of("A distance of 0", Made("running", 600, 0));
        foreach (var meters in new[] { 1, 49, 50, 5850, 5849, 12345 })
        {
            yield return Of($"{meters} m on foot", Made("running", 600, meters));
            yield return Of($"{meters} m of rowing", Made("rowing", 600, meters));
        }

        foreach (var seconds in new[] { 29, 30, 89, 90, 150 })
        {
            yield return Of($"A workout of {seconds} s", Made(seconds: seconds));
        }

        yield return Of("Zones of half a minute", Zoned(30, 29, 90, 150, 0));
        yield return Of("Zones under half a minute", Zoned(29, 10, 0, 0, 29));
        yield return Of("Bars on a half: 1, 3, 5 and 7 minutes of 8", Zoned(60, 180, 300, 420, 480));
        yield return Of("The longest zone is the first", Zoned(1200, 400, 100, 50, 10));
    }

    private static Workout Made(string sport = "strength_training", int seconds = 3120, int? meters = null, int? average = 148, int? maximum = 184, DateTimeOffset? start = null) =>
        Workout.Receive("polar", "Xk3aP0", sport, start ?? MadeUpWorkouts.Start, seconds, average, maximum, meters);

    private static Workout Zoned(params int[] seconds)
    {
        var workout = Made();
        workout.SetZones([.. seconds.Select((s, i) => (i + 1, (int?)(90 + (20 * i)), (int?)(110 + (20 * i)), s))]);
        return workout;
    }

    private static Case Of(string name, Workout workout, string? sensor = null, string zone = "Europe/Paris") => new(name, new { workout, sensor, zone }, () =>
    {
        var text = new Keys<Sessions>();
        var block = WatchBlock.Of(workout, TimeZoneInfo.FindSystemTimeZoneById(zone), text, sensor);
        var view = block.View;
        return new
        {
            view = new { view.Day, view.Time, end = view.End.ToString("HH:mm", CultureInfo.InvariantCulture), view.Minutes, view.Distance },
            block.Line,
            block.Dose,
            block.Distance,
            block.DistanceUnit,
            block.PaceLabel,
            block.Pace,
            block.PaceUnit,
            block.HeartRate,
            zones = block.Zones.Select(z => new { z.Number, z.Lower, z.Upper, z.Minutes, z.Percent }),
            block.Wrist,
            stack = ZoneStack.Of(workout) is { } stack ? new { zones = stack.Zones.Select(z => new { z.Number, z.Minutes }), stack.Total } : null,
        };
    });
}
