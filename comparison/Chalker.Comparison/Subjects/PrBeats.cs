using Chalker.Domain;
using Chalker.Web.Pages.Prs;

namespace Chalker.Comparison.Subjects;

/// <summary>What an athlete has to beat on a lift at 1, 3 and 5 reps, for a PR session (ADR 0045): <see cref="Beat"/>.</summary>
internal sealed class PrBeats : Subject
{
    private static readonly Movement[] Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift)];
    private static readonly DateOnly Today = new(2026, 12, 12);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing to go on");
        yield return Of("A PR at one rep count, an estimate at the others", Record("Back squat", 3, 100, 40), Record("Back squat", 3, 105, 20), Record("Back squat", 3, 105, 10));
        yield return Of("An estimate from another lift", Record("Deadlift", 1, 140, 5));
        yield return Of("A PR of the day counts, one of the next day does not", Record("Back squat", 1, 100, 0), Record("Back squat", 1, 120, -1), Record("Back squat", 5, 90, -1));
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    private static Case Of(string name, params RepMaxRecord[] records)
    {
        var lift = MadeUp.Lift("Back squat");
        return new(name, new { liftId = lift.Id, records, today = Today }, () => RepMaxRecord.RepChoices.Select(reps =>
        {
            var beat = Beat.Of(lift, reps, Lifts, records, MadeUp.Movements, Today);
            return new { beat.Kind, beat.LoadKg, beat.Date, beat.Estimate };
        }));
    }
}
