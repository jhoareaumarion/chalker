using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The pace of a workout, by sport: <see cref="WorkoutPace"/>.</summary>
internal sealed class WorkoutPaces : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var sport in WorkoutPace.Units.Keys.Concat(["strength_training", "other", "", "Running", "toString"]))
        {
            yield return Of($"\"{sport}\", 5830 m in 31 min 23", sport, 5830, 1883);
        }

        yield return Of("No distance", "running", null, 1883);
        yield return Of("A distance of 0", "running", 0, 1883);
        yield return Of("A distance below 0", "running", -1, 1883);
        yield return Of("No duration", "running", 5830, 0);
        yield return Of("A duration below 0", "cycling", 5830, -1);

        // The last bit of the double depends on the order of the operations.
        yield return Of("10 km in 50 min 01, by kilometre", "running", 10000, 3001);
        yield return Of("5001 m in 25 min, by 500 m", "rowing", 5001, 1500);
        yield return Of("5001 m in 25 min, by 100 m", "swimming", 5001, 1500);
        yield return Of("10 km in 50 min 01, by hour", "cycling", 10000, 3001);
        yield return Of("A metre in a second", "rowing", 1, 1);
    }

    private static Case Of(string name, string sport, int? distanceMeters, int durationSeconds) =>
        new(name, new { sport, distanceMeters, durationSeconds }, () => WorkoutPace.Of(sport, distanceMeters, durationSeconds));
}
