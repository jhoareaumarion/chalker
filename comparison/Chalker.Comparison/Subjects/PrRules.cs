using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>PR status, from the records of one lift and rep count (ADR 0007): <see cref="Domain.PrRules"/>, on each record as if it had just been entered.</summary>
internal sealed class PrRules : Subject
{
    private static readonly DateOnly Day = new(2026, 12, 12);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No record");
        yield return Of("A first record", Record(100, 0));
        yield return Of("Heavier each time", Record(100, 0), Record(90, 200), Record(97.5m, 30));
        yield return Of("Lighter each time", Record(90, 0), Record(97.5m, 30), Record(100, 200));
        yield return Of("The heaviest is the oldest entered last", Record(80, 5), Record(85.25m, 3), Record(110, 400));
        yield return Of("A past PR between two others", Record(105, 28), Record(97.5m, 300), Record(95, 365), Record(96, 100));
        yield return Of("Equal loads on two dates", Record(100, 5), Record(100, 70));
        yield return Of("Equal loads, lighter than the PR", Record(95, 5), Record(95, 70), Record(100, 30), Record(90, 80));
        yield return Of("Equal loads of the same day, by when they were entered", Record(100, 5, 3), Record(100, 5, 1), Record(100, 5, 2));
        yield return Of("Two loads of the same day, the lighter entered first", Record(100, 5, 2), Record(95, 5, 1));
        yield return Of("Two loads of the same day, the heavier entered first", Record(95, 5, 2), Record(100, 5, 1));
        yield return Of("A tenth of a gram apart", Record(100.01m, 5), Record(100, 6), Record(99.99m, 7));
    }

    private static RepMaxRecord Record(decimal loadKg, int daysAgo, int entered = 0) =>
        MadeUp.Record(MadeUp.Lift("Back squat"), 3, loadKg, Day.AddDays(-daysAgo), MadeUp.Created.AddMinutes(entered));

    private static Case Of(string name, params RepMaxRecord[] records) => new(name, new { records }, () => new
    {
        order = Domain.PrRules.DisplayOrder(records),
        current = Domain.PrRules.CurrentPr(records),
        prsAtTheirDate = Domain.PrRules.PrsAtTheirDate(records),
        outcomes = records.Select(r => Outcome(Domain.PrRules.OnEntry(r, records))),
    });

    private static object Outcome(EntryOutcome outcome) => outcome switch
    {
        EntryOutcome.NewPr o => new { kind = "newPr", previous = o.Previous },
        EntryOutcome.EqualsCurrentPr o => new { kind = "equalsCurrentPr", current = o.Current },
        EntryOutcome.NotPr o => new { kind = "notPr", current = o.Current, wasPrAtItsDate = o.WasPrAtItsDate },
        _ => throw new NotSupportedException(),
    };
}
