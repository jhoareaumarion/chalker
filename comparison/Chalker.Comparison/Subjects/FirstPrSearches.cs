using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The search of a first PR (ADR 0045): <see cref="FirstPrSearch"/>.</summary>
internal sealed class FirstPrSearches : Subject
{
    private static readonly bool[] Bodies = [true, false];

    protected override IEnumerable<Case> Cases()
    {
        MuscleLevels muscles = new([], [], []);
        SeedMovement[] seeds =
        [
            .. MadeUp.Movements.All.Where(m => m.IsLift),
            new("A squat by its family only", true, "squat", null, muscles),
            new("A squat by its pattern only", true, "press", null, muscles, Pattern: "squat"),
            new("A deadlift by its family only", true, "deadlift", null, muscles, Pattern: "clean"),
            new("A deadlift by its pattern only", true, "press", null, muscles, Pattern: "hinge"),
        ];
        yield return new("The lifts of the lower body", new { seeds }, () => seeds.Select(FirstPrSearch.LowerBody));

        decimal[] loads = [20m, 30m, 487.5m, 490m, 490.01m, 495m, 497.5m, 497.51m, 500m];
        foreach (var reserve in Enumerable.Range(0, 7))
        {
            yield return new($"After a set with {reserve} reps left", new { reserve, loads }, () => new
            {
                stops = FirstPrSearch.Stops(reserve),
                rest = FirstPrSearch.RestSeconds(reserve),
                bodies = Bodies.Select(lower => new { add = FirstPrSearch.Add(lower, reserve), next = loads.Select(l => FirstPrSearch.Next(l, lower, reserve)) }),
            });
        }
    }
}
