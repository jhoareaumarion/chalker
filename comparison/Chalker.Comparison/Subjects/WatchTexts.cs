using Chalker.Domain;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The words around the figures of a watch, with the texts of the site: <see cref="WatchBlock"/>, <see cref="ZoneStack"/> and <see cref="ConnectedWatches"/>.</summary>
internal sealed class WatchTexts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A strength workout with everything", MadeUpWorkouts.Full());
        yield return Of("At the wrist, without its maximum", MadeUpWorkouts.Full(), sensor: "wrist");
        yield return Of("In the morning, in New York", MadeUpWorkouts.Full(), zone: "America/New_York");
        yield return Of("Before ten in the morning", Beating(148, 184, new(2026, 12, 15, 8, 5, 0, TimeSpan.FromHours(1))));
        yield return Of("Without zones", Beating(148, 184));
        yield return Of("An average alone", Beating(148, null));
        yield return Of("A maximum alone", Beating(null, 184));
        yield return Of("Neither", Beating(null, null));

        string?[] devices = [null, "Vantage V3", "Forerunner 265", "Forerunner 265 Music", "Venu 3 S 2", "Fenix7", " 5", ""];
        foreach (var provider in new[] { "polar", "garmin", "withings", "other" })
        {
            yield return new($"Sources: {provider}", new { provider, devices }, () => devices.Select(d => ConnectedWatches.Source(provider, d)));
        }
    }

    private static Workout Beating(int? average, int? maximum, DateTimeOffset? start = null)
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "strength_training", start ?? MadeUpWorkouts.Start, 3120, average, maximum, null);
        workout.SetHeartRate([.. Enumerable.Range(0, 624).Select(i => (int?)(100 + (i % 85)))], Workout.HeartRateStepSeconds);
        return workout;
    }

    private static Case Of(string name, Workout workout, string? sensor = null, string zone = "Europe/Paris") => new(name, new { workout, sensor, zone }, () =>
    {
        var text = SessionTextData.Texts<Web.Resources.Sessions>();
        var block = WatchBlock.Of(workout, TimeZoneInfo.FindSystemTimeZoneById(zone), text, sensor);
        var drawn = block.Chart is { } chart ? Drawing.Of(chart) : [];
        return new
        {
            block.Line,
            block.HeartRate,
            chart = drawn.Count > 0 ? drawn[0] : null,
            peak = drawn.FirstOrDefault(l => l.StartsWith("title ", StringComparison.Ordinal)),
            stack = ZoneStack.Of(workout)?.Label(text),
        };
    });
}
