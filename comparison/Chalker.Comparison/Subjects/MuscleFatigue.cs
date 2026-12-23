using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The estimated fatigue of each muscle (ADR 0036): <see cref="Domain.MuscleFatigue"/>. The share left of a score comes
/// from Math.Pow, so every age of the window is here, with the priority that follows from the fatigue.
/// </summary>
internal sealed class MuscleFatigue : Subject
{
    private static readonly DateOnly Today = new(2027, 1, 3);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No session");
        foreach (var age in Enumerable.Range(-1, 10))
        {
            yield return Of($"One session, {age} days ago", (age, new() { ["quads"] = 1, ["glutes"] = 10, ["lats"] = 40, ["delts"] = 8.333333m, ["abs"] = 0.1666666666666666666666666667m, ["calves"] = 0 }));
        }

        yield return Of("A session every day", [.. Enumerable.Range(0, 9).Select(age => (age, new Dictionary<string, decimal> { ["quads"] = 5, ["glutes"] = 2.5m, ["lats"] = 5m / 3, ["abs"] = 0.7m }))]);
        yield return Of("Two sessions the same day and one the day before", (0, new() { ["quads"] = 6 }), (0, new() { ["quads"] = 1.5m, ["pecs"] = 3 }), (1, new() { ["quads"] = 7, ["lats"] = 4 }));
        // What is left after 3 and 6 days is exactly 1/4 and 1/16.
        yield return Of("On each threshold", (0, new() { ["quads"] = 10, ["glutes"] = 5, ["calves"] = 2 }), (3, new() { ["lats"] = 40, ["traps"] = 20, ["pecs"] = 8 }), (6, new() { ["delts"] = 160, ["biceps"] = 80, ["triceps"] = 32 }));
        yield return Of("Just under each threshold", (0, new() { ["quads"] = 9.999999m, ["glutes"] = 4.999999m, ["calves"] = 1.999999m }), (3, new() { ["lats"] = 39.99999m, ["traps"] = 19.99999m, ["pecs"] = 7.99999m }));
        yield return Of("Around each threshold of the priority", (0, new() { ["quads"] = 4, ["glutes"] = 4.000001m, ["calves"] = 7, ["lats"] = 7.000001m, ["traps"] = 9, ["pecs"] = 9.000001m }), (3, new() { ["delts"] = 16, ["biceps"] = 28, ["triceps"] = 36 }));
    }

    private static Case Of(string name, params (int Age, Dictionary<string, decimal> Scores)[] sessions)
    {
        var scored = sessions.Select(s => (PerformedOn: Today.AddDays(-s.Age), Scores: (IReadOnlyDictionary<string, decimal>)s.Scores)).ToList();
        return new(name, new { sessions = scored.Select(s => new { s.PerformedOn, s.Scores }), today = Today, muscles = MovementCatalogue.Muscles }, () =>
        {
            var fatigue = Domain.MuscleFatigue.Estimate(scored, Today);
            return new
            {
                fatigue,
                levels = Domain.MuscleFatigue.Of(scored, Today),
                priority = Domain.MusclePriority.Levels(new Dictionary<string, decimal>(), fatigue),
            };
        });
    }
}
