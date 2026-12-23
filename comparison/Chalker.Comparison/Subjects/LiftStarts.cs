using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The 1RM a Renfo starts each lift of the seed from (ADR 0046): <see cref="LiftStart"/>, by sex.</summary>
internal sealed class LiftStarts : Subject
{
    private static readonly Movement[] Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift)];
    private static readonly DateOnly Today = new(2026, 12, 12);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing to go on, a man", Sex.Men);
        yield return Of("Nothing to go on, a woman", Sex.Women);
        yield return Of("Nothing to go on, the sex not chosen", null);

        yield return Of("Its own record, else an estimate, else a base", Sex.Women, Record("Back squat", 1, 105), Record("Power clean", 1, 67.5m), Record("Push press", 3, 62.5m), Record("Snatch", 5, 53));
        yield return Of("Its own record wins over a more recent one of its family, whatever its reps", Sex.Men, Record("Clean", 5, 50, 200), Record("Squat clean", 1, 100), Record("Clean", 3, 40));
        yield return Of("A record of the next day does not count", Sex.Men, Record("Back squat", 1, 105, -1));
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo = 0) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    private static Case Of(string name, Sex? sex, params RepMaxRecord[] records) => new(name, new { sex, records }, () =>
        Lifts.Select(lift => new
        {
            @base = LiftStart.Base(lift.NameKey, sex),
            start = LiftStart.Of(lift, Lifts, records, MadeUp.Movements, Today, sex) is { } start ? new { max = start, isRecord = start.IsRecord } : null,
        }));
}
