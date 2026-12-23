using System.Reflection;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The constants of the load, the nights, the workouts and the weight, by the name of their class and theirs.</summary>
internal sealed class WatchConstants : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var type in new[] { typeof(BodyWeight), typeof(BodyWeightInput), typeof(NightBands), typeof(ReceivedValue), typeof(Regularity), typeof(Domain.Trends), typeof(WeightOfDay), typeof(WeightSincePr), typeof(Workout) })
        {
            yield return new(type.Name, new { type = type.Name }, () => type.GetFields(BindingFlags.Static | BindingFlags.Public)
                .Where(f => f.IsLiteral || f.FieldType == typeof(decimal)).ToDictionary(f => f.Name, f => f.GetValue(null)));
        }

        yield return new("WorkoutMatching", new { type = "WorkoutMatching" }, () => new Dictionary<string, object>
        {
            ["DefaultDuration"] = WorkoutMatching.DefaultDuration.TotalMilliseconds,
            ["Margin"] = WorkoutMatching.Margin.TotalMilliseconds,
        });
        yield return new("Sports", new { type = "Sports" }, () => new Dictionary<string, object> { ["Units"] = WorkoutPace.Units, ["CardioSports"] = Workout.CardioSports });
    }
}
