using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What <see cref="SessionText"/> writes, in what order, with words made up here and in the test of the app; the words of
/// the site are compared with the texts of the parts.
/// </summary>
internal sealed class SessionTexts : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Write(name, session);
        }

        yield return Write("A text of several lines, with spaces and blank ones", MadeUp.Session(At, MadeUp.FreeForm("  Footing au parc\u00a0\r\n\n \u00a0\npuis étirements.  ")));
        yield return Write("A text beside lines", MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "8")) with { Description = "Lent\nSans pause" }));
        yield return Write("A text beside a buy-in", MadeUp.Session(At, MadeUp.Amrap("12", "5", "0", MadeUp.Line("Echo bike", null, ("cal", "15")) with { BuyIn = true }, MadeUp.Line("Wall ball", "15")) with { Description = "Sans pause\nEnsemble" }));
        yield return Write("A text beside blocks", MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "8") with { Block = 0 }, MadeUp.Line("Push-up", "8") with { Block = 1 }) with { BlockRounds = ["1", "3"], Description = "Lent" }));
        yield return Write("A Renfo done twice", MadeUp.Session(At, MadeUp.Renfo("2", MadeUp.Line("Ring row", "8"))));

        yield return Write("An AMRAP done twice", MadeUp.Session(At, MadeUp.Amrap("12", "5", "0", MadeUp.Line("Ring row", "8")) with { Times = "2" }));

        // The form of the site keeps one round in the blocks of a Renfo.
        var both = MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "8") with { Block = 0 }, MadeUp.Line("Push-up", "8") with { Block = 1 }) with { BlockRounds = ["2", "3"] });
        SessionTextData.Set(both.Parts[0], nameof(SessionPart.Times), (short)2);
        yield return Write("A Renfo in blocks done twice", both);

        yield return Write("Reps that go down together", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Thruster", "43", "43", "43"), Ladder("Pull-up", null, null, null))));
        yield return Write("Reps that go down together, their line without the reps", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Power clean", "43", "43", "43"))), namesOnly: true);
        yield return Write("Reps that go down with a load that changes", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Pull-up", null, null, null), Ladder("Thruster", "43", "43", "40"))));
        yield return Write("Reps that go down with a load in one set", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Thruster", "43", null, null))));
        yield return Write("Reps that go down with a pair in one set", MadeUp.Session(At, MadeUp.ForTime("12", "5:12",
            new LineFields(MadeUp.Movement("Devil press").Id, "9", [new("kg", "10", Pair: true)], MoreSets: [new("6", [new("kg", "10")])]))));
        yield return Write("Reps that differ from a line to the other", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Thruster", null, null, null), MadeUp.Line("Pull-up", "9") with { MoreSets = [MadeUp.Set("15"), MadeUp.Set("21")] })));
        yield return Write("Fewer sets on a line than on the other", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Thruster", null, null, null), MadeUp.Line("Pull-up", "21") with { MoreSets = [MadeUp.Set("15")] })));
        yield return Write("The same reps in each set", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", MadeUp.Line("Pull-up", "10") with { MoreSets = [MadeUp.Set("10")] })));
        yield return Write("A set without reps", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", MadeUp.Line("Pull-up", "10") with { MoreSets = [MadeUp.Set(null), MadeUp.Set("8")] })));
        yield return Write("Reps that go down in blocks", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Pull-up", null, null, null) with { Block = 0 }) with { BlockRounds = ["2"] }));
        yield return Write("Reps that go down in an AMRAP", MadeUp.Session(At, MadeUp.Amrap("12", "1", "0", Ladder("Pull-up", null, null, null))));

        // Only an AMRAP takes a buy-in: a For Time with one, as a part built another way could be.
        var buyIn = MadeUp.Session(At, MadeUp.ForTime("12", "5:12", Ladder("Pull-up", null, null, null)));
        buyIn.Parts[0].Movements.ForEach(m => SessionTextData.Set(m, nameof(PartMovement.IsBuyIn), true));
        yield return Write("Reps that go down in a buy-in", buyIn);

        var unknown = MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "8"), MadeUp.Line("Movement not loaded", "9"), MadeUp.Line("Push-up", "10")));
        unknown.Parts[0].Movements.Where(m => m.Position == 1).ToList().ForEach(m => SessionTextData.Set(m, nameof(PartMovement.Movement), null));
        yield return Write("A line whose movement is not loaded", unknown, [new(PrescriptionChange.Movement, 1, "Pull-up")]);

        var changed = MadeUp.Session(At, MadeUp.ForTime("12", "5:12", MadeUp.Line("Thruster", "21"), MadeUp.Line("Ring row", "21")));
        yield return Write("A part that changes nothing", changed, []);
        yield return Write("A movement in place of another", changed, [new(PrescriptionChange.Movement, 1, "Pull-up")]);
        yield return Write("Two movements replaced at the same line, one without its name", changed, [new(PrescriptionChange.Movement, 1, "Pull-up"), new(PrescriptionChange.Movement, 1), new(PrescriptionChange.Movement, 1, "Chin-up")]);
        yield return Write("Changes that are not a movement", changed, [new(PrescriptionChange.Reps, 0, "Thruster"), new(PrescriptionChange.TimeCap), new(PrescriptionChange.Quantity, 1, "Ring row", 12.5m, QuantityUnit.Kg)]);
        yield return Write("A Force part that changes something", MadeUp.Session(At, MadeUp.Force("Deadlift", ("5", "100"))), [new(PrescriptionChange.Movement, 0, "Back squat")]);
    }

    private static Case Write(string name, Session session, IReadOnlyList<PrescriptionDifference>? differences = null, bool namesOnly = false) => new(name,
        new { session, differences, namesOnly },
        () => SessionText.Write("Le titre", session, _ => differences, Words(namesOnly)));

    private static SessionTextWords Words(bool namesOnly) => new(
        Head: part => $"PARTIE {part.Position}",
        Score: part => part is AccessoryPart or FreeFormPart or RestPart ? null : $"de {part.Position}",
        ScoreLine: score => $"Score {score}",
        Intervals: part => part is EmomPart emom ? $"{emom.IntervalCount} × {emom.IntervalSeconds}" : null,
        Headings: part => part.BlockRounds is not null
            ? part.Blocks().Select((block, at) => (Line: part.Blocks().Take(at).Sum(b => b.Lines.Count), Title: $"{block.Rounds} tours")).ToDictionary(h => h.Line, h => h.Title)
            : part.Lines().Count(l => l[0].IsBuyIn) is > 0 and var buyIn ? new() { [0] = "D’abord", [buyIn] = "Ensuite" } : [],
        Rounds: rounds => $"{rounds} fois",
        Heading: heading => $"{heading} :",
        Line: (_, sets) => (namesOnly ? "" : string.Concat(sets.Select(s => $"{s.Reps?.ToString(CultureInfo.InvariantCulture) ?? "sans"} "))) + sets[0].Movement!.Name,
        LiftName: (strength, lift) => strength.SetsOf(lift)[0].Lift!.Name,
        Sets: (strength, lift) => strength.SetsOf(lift).Select(s => $"{s.Reps} reps"),
        InPlaceOf: movement => $"(et non {movement})",
        Modified: "changé");

    /// <summary>21, 15 then 9 reps, each with its load.</summary>
    private static LineFields Ladder(string movement, string? first, string? second, string? third)
    {
        static (string, string)[] Kg(string? load) => load is null ? [] : [("kg", load)];
        return MadeUp.Line(movement, "21", Kg(first)) with { MoreSets = [MadeUp.Set("15", Kg(second)), MadeUp.Set("9", Kg(third))] };
    }
}
