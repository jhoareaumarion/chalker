using Chalker.Domain;
using Chalker.Web.Pages.Prs;

namespace Chalker.Comparison.Subjects;

/// <summary>The lifts worth retesting (ADR 0048) and the age of their PR in months: <see cref="Domain.PrRetests"/>.</summary>
internal sealed class PrRetests : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 17);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No record", [], Force("Back squat", 1, 2, 3));
        yield return Of("Never trained since", [Record("Back squat", 1, 100, 100)]);
        foreach (var age in new[] { 83, 84, 85, 106, 107, 137, 365, 761, 1000 })
        {
            yield return Of($"A PR of {age} days", [Record("Back squat", 5, 100, age)], Force("Back squat", 1, 2, 3));
        }

        yield return Of("Two sessions are not enough", [Record("Back squat", 1, 100, 100)], Force("Back squat", 1, 2));
        yield return Of("Two parts of one session are one session", [Record("Back squat", 1, 100, 100)], [.. Force("Back squat", 1, 1, 2)]);
        yield return Of("A session of the day of the PR, or before, does not count", [Record("Back squat", 1, 100, 100)], Force("Back squat", 100, 101, 1, 2));
        yield return Of("A session of the day after counts", [Record("Back squat", 1, 100, 100)], Force("Back squat", 99, 1, 2));
        yield return Of("A Renfo planned for the lift is enough", [Record("Back squat", 3, 100, 100)], Renfo("Back squat", 90));
        yield return Of("A Renfo of the day of the PR is not", [Record("Back squat", 3, 100, 100)], Renfo("Back squat", 100));
        yield return Of("A Renfo of another lift is not", [Record("Back squat", 3, 100, 100)], [Renfo("Deadlift", 90), .. Force("Deadlift", 1, 2, 3)]);
        yield return Of("The last training, in any order, is of either kind", [Record("Back squat", 3, 100, 100)], [.. Force("Back squat", 30, 10, 20), Renfo("Back squat", 15)]);
        yield return Of("A heavier recent record ends it, a lighter one does not", [Record("Back squat", 5, 100, 100), Record("Back squat", 5, 105, 10), Record("Deadlift", 5, 100, 100), Record("Deadlift", 5, 95, 10)], [.. Force("Back squat", 1, 2, 3), .. Force("Deadlift", 1, 2, 3)]);
        yield return Of("The last trained first, then the oldest PR, then the lowest rep count",
            [Record("Back squat", 5, 100, 300), Record("Back squat", 3, 110, 300), Record("Back squat", 1, 120, 200), Record("Deadlift", 1, 150, 100)], Renfo("Back squat", 20), Renfo("Deadlift", 2));
        yield return Of("Two lifts alike keep the order of the records", [Record("Deadlift", 1, 150, 100), Record("Back squat", 1, 120, 100), Record("Bench press", 1, 80, 100)], Renfo("Back squat", 2), Renfo("Bench press", 2), Renfo("Deadlift", 2));
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    /// <summary>One Force part on each of these days; a day given twice is one session.</summary>
    private static Domain.PrRetests.Training[] Force(string lift, params int[] daysAgo)
    {
        var sessions = daysAgo.Distinct().ToDictionary(d => d, _ => Guid.NewGuid());
        return [.. daysAgo.Select(d => new Domain.PrRetests.Training(sessions[d], Today.AddDays(-d), MadeUp.Lift(lift).Id, false))];
    }

    private static Domain.PrRetests.Training Renfo(string lift, int daysAgo) => new(Guid.NewGuid(), Today.AddDays(-daysAgo), MadeUp.Lift(lift).Id, true);

    private static Case Of(string name, RepMaxRecord[] records, params Domain.PrRetests.Training[] trained) => new(name, new { records, trained, today = Today }, () =>
        Domain.PrRetests.Of(records, trained, Today).Select(c => new { candidate = c, months = RetestCandidates.Months(c, Today) }));
}
