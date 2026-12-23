using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What the parts of the ready-made sessions say of themselves: lines, blocks, sets, scores. The tests of the app take
/// their ready-made sessions from these inputs.
/// </summary>
internal sealed class Sessions : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return new(name, new { session }, () => session.Parts.Select(part => new
            {
                lines = part.Lines().Select(Ids),
                blocks = part.Blocks().Select(b => new { b.Rounds, lines = b.Lines.Select(Ids) }),
                canBeWarmup = part.CanBeWarmup,
                hasScore = part.HasScore,
                isWod = SessionRun.IsWod(part),
                sets = part.Movements.Select(m => new
                {
                    rounds = part.RoundsOf(m),
                    quantities = m.OrderedQuantities().Select(q => q.Unit),
                    count = PartMovement.Count(m.Reps, Counts(m)),
                    countedUnit = PartMovement.CountedUnit(Counts(m)),
                }),
                own = Own(part),
            }));
        }
    }

    private static object? Own(SessionPart part) => part switch
    {
        AmrapPart amrap => new { hasBuyIn = amrap.HasBuyIn, isMaxReps = amrap.IsMaxReps },
        EmomPart emom => new { totalSeconds = emom.TotalSeconds, inTurn = emom.InTurn, showsIntervals = emom.ShowsIntervals },
        StrengthPart strength => new
        {
            heaviest = strength.Heaviest().Select(h => new { h.LiftId, h.LoadKg }),
            lifts = strength.LiftIds().Select(id => new
            {
                id,
                sets = strength.SetsOf(id).Select(s => s.Id),
                groups = Groups(strength, id, true),
                withoutWarmups = Groups(strength, id, false),
            }),
        },
        _ => null,
    };

    private static IEnumerable<Guid> Ids(IReadOnlyList<PartMovement> line) => line.Select(m => m.Id);

    private static IEnumerable<(QuantityUnit, decimal)> Counts(PartMovement set) => set.Quantities.Select(q => (q.Unit, q.Value));

    private static IEnumerable<object> Groups(StrengthPart part, Guid lift, bool withWarmups) =>
        part.GroupedSets(lift, withWarmups).Select(g => new { g.Count, g.Reps, g.LoadKg, g.Warmup, g.Failed, g.Percent });
}
