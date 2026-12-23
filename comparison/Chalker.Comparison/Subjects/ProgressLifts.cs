using Chalker.Domain;
using Chalker.Web.Pages.Prs;

namespace Chalker.Comparison.Subjects;

/// <summary>The lifts that « Progrès » shows, two records with a ratio at least: <see cref="ProgressModel.Qualifying"/>.</summary>
internal sealed class ProgressLifts : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static readonly int[] DaysWeighed = [0, 3, 50, 100, 101];

    protected override IEnumerable<Case> Cases()
    {
        var weights = DaysWeighed.Select(days => BodyWeight.Typed(new(80m, Today.AddDays(-days)), MadeUp.Created)).ToArray();
        yield return Of("No record", weights, []);
        yield return Of("No weight", [], [Record("Back squat", 1, 0), Record("Back squat", 1, 3)]);
        yield return Of("One record of each lift", weights, [Record("Back squat", 1, 0), Record("Deadlift", 1, 3)]);
        yield return Of("Two records, of two rep counts", weights, [Record("Back squat", 1, 0), Record("Deadlift", 1, 3), Record("Back squat", 5, 100)]);
        yield return Of("A record without a weight in its 7 days does not count", weights, [Record("Back squat", 1, 0), Record("Back squat", 1, 20), Record("Deadlift", 3, 20), Record("Deadlift", 3, 44), Record("Deadlift", 1, 50)]);
        yield return Of("Two lifts", weights, [Record("Deadlift", 1, 0), Record("Back squat", 1, 44), Record("Back squat", 3, 50), Record("Deadlift", 1, 97)]);
    }

    private static RepMaxRecord Record(string lift, int reps, int daysAgo) =>
        MadeUp.WithId(MadeUp.Record(MadeUp.Lift(lift), reps, 100 + daysAgo, Today.AddDays(-daysAgo)), $"{lift} {reps} {daysAgo}");

    private static Case Of(string name, BodyWeight[] weights, RepMaxRecord[] records) => new(name, new { weights, records }, () =>
        ProgressModel.Qualifying(records, WeightOfDay.Of(weights)).Select(g => new { movementId = g.Key, records = g.Select(r => r.Id).Order() }));
}
