using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The weekly volume of each muscle over the last 21 days (ADR 0039): <see cref="Domain.MuscleVolume"/>.</summary>
internal sealed class MuscleVolume : Subject
{
    private static readonly DateOnly Today = new(2027, 1, 8);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No session", 0);
        foreach (var age in new[] { -400, -1, 0, 1, 5, 6, 7, 10, 13, 19, 20, 21, 400 })
        {
            yield return Of($"A first session {age} days ago", age, (age, new() { ["quads"] = 10, ["glutes"] = 5, ["abs"] = 0.5m }));
        }

        yield return Of("The first and the last day of the window, and around them", 30,
            (21, new() { ["quads"] = 30 }), (20, new() { ["glutes"] = 7 }), (0, new() { ["lats"] = 15, ["glutes"] = 8 }), (-1, new() { ["quads"] = 30 }));
        yield return Of("Several sessions, two of them the same day", 10,
            (10, new() { ["quads"] = 8.333333m, ["calves"] = 0 }), (3, new() { ["quads"] = 2.5m }), (3, new() { ["quads"] = 0.25m, ["pecs"] = 1.1m }));
        // 11 / 7 weeks: 15.714285714285714 a week is not exact.
        yield return Of("On each threshold", 20,
            (2, new() { ["quads"] = 30, ["glutes"] = 29.99m, ["lats"] = 15, ["abs"] = 14.99m, ["pecs"] = 0.003m, ["calves"] = 0.0029m, ["delts"] = 0.0014m, ["biceps"] = 0 }));
        yield return Of("Thirds of a set that add up to the threshold", 20,
            [.. Enumerable.Range(0, 9).Select(age => (age, new Dictionary<string, decimal> { ["quads"] = 10m / 3, ["glutes"] = 5m / 3 }))]);
        yield return Of("Only sessions out of the window", 60, (60, new() { ["quads"] = 30 }), (25, new() { ["quads"] = 30 }));
    }

    private static Case Of(string name, int ageOfFirst, params (int Age, Dictionary<string, decimal> Scores)[] sessions)
    {
        var firstDone = Today.AddDays(-ageOfFirst);
        var scored = sessions.Select(s => (PerformedOn: Today.AddDays(-s.Age), Scores: (IReadOnlyDictionary<string, decimal>)s.Scores)).ToList();
        return new(name, new { firstDone, sessions = scored.Select(s => new { s.PerformedOn, s.Scores }), today = Today, muscles = MovementCatalogue.Muscles }, () =>
        {
            var historyDays = Domain.MuscleVolume.HistoryDays(firstDone, Today);
            var volume = Domain.MuscleVolume.Of(scored, Today, historyDays);
            return new { historyDays, volume, levels = Domain.MuscleVolume.Levels(volume) };
        });
    }
}
