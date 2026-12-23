using Chalker.Domain;
using Chalker.Web.FigurePictograms;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>A saved session as the steps hold it to correct it: every part, then every form of a line for each kind of movement.</summary>
internal sealed class SessionSteps : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    private static readonly MovementChoices Choices = new(MadeUp.AllMovements, MadeUp.Movements);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session);
        }

        // Each way to count, and each kind of load.
        string[] movements = ["Back squat", "DB Row", "KB Goblet squat", "Wall ball", "Box jump", "DB Box step-up", "Row erg", "Run", "Plank", "Pull-up", "Farmer carry", "Zercher carry"];
        foreach (var movement in movements)
        {
            // Outside a Renfo, a movement of each kind of load is enough.
            foreach (var (form, session, interval) in Forms().Take(movement is "Back squat" or "DB Row" or "Box jump" or "Run" ? 3 : 1))
            {
                yield return Of($"One set of {movement} in {form}", SessionTextData.With(session, movement, SessionTextData.OneSet.Select(set => new[] { set }), interval));
            }
        }

        foreach (var movement in new[] { "DB Row", "Box jump", "Run" })
        {
            foreach (var (form, session, interval) in Forms())
            {
                yield return Of($"Several sets of {movement} in {form}", SessionTextData.With(session, movement, SessionTextData.SeveralSets, interval));
            }
        }

        // Without a set to type, a Renfo is made of rounds, whatever else it holds.
        yield return Of("A Renfo of the same set several times, done twice", SessionTextData.With(MadeUp.Session(At, MadeUp.Renfo("2", MadeUp.Line("Burpee", "1"))), "DB Row", SessionTextData.SeveralSets));

        var alone = MadeUp.Line("Burpee", null);
        yield return Of("An AMRAP of one movement in two sets", MadeUp.Session(At, MadeUp.Amrap("8", "0", "41", alone with { MoreSets = [MadeUp.Set(null)] })));
        yield return Of("A Renfo in blocks whose movements have several sets", MadeUp.Session(At, MadeUp.Renfo("1", alone with { Reps = "8", Block = 0, MoreSets = [MadeUp.Set("8")] }, alone with { Reps = "8", Block = 1 }) with { BlockRounds = ["3", "2"] }));
        var slots = SessionTextData.With(MadeUp.Session(At, MadeUp.Emom("60", "10", "50", alone)), "Burpee", [[new(8, []), new(6, [])], [new(8, []), new(6, [])]], 90);
        slots.Parts[0].Movements.Where(m => m.Position == 1).ToList().ForEach(m => SessionTextData.Set(m, nameof(PartMovement.IntervalSeconds), null));
        yield return Of("An EMOM in turn whose second movement has no time", slots);
        yield return Of("An AMRAP of one movement, and of two without reps", MadeUp.Session(At, MadeUp.Amrap("8", "0", "41", alone), MadeUp.Amrap("8", "2", "3", alone, alone),
            MadeUp.Amrap("8", "0", "41", alone with { BuyIn = true }, alone), MadeUp.Amrap("8", "3", "0", MadeUp.Line("Burpee", "10")), MadeUp.Amrap("12", "4", "0", MadeUp.Line("Burpee", "10")) with { DurationSeconds = "30", Times = "3" }));
        var capped = MadeUp.ForTime("9", null, MadeUp.Line("Burpee", "10")) with { Outcome = ForTimeOutcome.Capped };
        yield return Of("For Time with every outcome", MadeUp.Session(At, MadeUp.ForTime("12", "10:05", alone) with { CapSeconds = "30" }, MadeUp.ForTime(null, "0:59", alone), capped with { RepsMissing = "3" }, capped with { RepsAtCap = "0" }));
        yield return Of("EMOM of other intervals", MadeUp.Session(At, MadeUp.Emom("90", "9", "2", alone), MadeUp.Emom("120", "9", "5", alone with { Interval = "2:00" }), MadeUp.Emom("60", "9", "1", alone with { Interval = "1:00" })));
        yield return Of("Words, a note, a text read from a board", MadeUp.Session(At, MadeUp.FreeForm("Footing"), MadeUp.Rest("1:30"), MadeUp.Amrap("8", "2", "3", alone) with { Description = "Sans pause", SourceText = "AMRAP 8" }, MadeUp.Force("Deadlift", ("5", "100")) with { Note = "Pause en bas", SourceText = "Deadlift" }));
        var uncapped = MadeUp.Session(At, MadeUp.Force("Deadlift", ("5", "100")));
        SessionTextData.Set(uncapped.Parts[0], nameof(StrengthPart.CapSeconds), null);
        yield return Of("A Force part without a cap", uncapped);
        yield return Of("Sets of a lift that follow one another", MadeUp.Session(At, MadeUp.Force("Deadlift", ("5", "100")) with
        {
            Sets = [new("5", "62,5", Warmup: true), new("5", "62,5"), new("5", "62,5"), new("4", "62,5"), new("4", "65"), new("4", "65", Failed: true), new("4", "65", Percent: "80"), new("4", "65", Percent: "80"), new("3", "70", RepsInReserve: 3), new("3", "70", RepsInReserve: 1), new("3", "70", RepsInReserve: 1), new("5", "62,5")],
        }));
        yield return Of("Holds planned, with a load in one set, with reps, and in a warm-up", MadeUp.Plan(At,
            MadeUp.Renfo("1", MadeUp.Line("Farmer carry", null, ("kg", "24")) with { MoreSets = [MadeUp.Set(null)] }, MadeUp.Line("Overhead hold", null), MadeUp.Line("Farmer carry", "2", ("kg", "24")), MadeUp.Line("Front rack hold", null, ("s", "30"))),
            MadeUp.Renfo("2", MadeUp.Line("Farmer carry", null, ("kg", "24")) with { Warmup = true }, MadeUp.Line("Plank", null)),
            MadeUp.Renfo("2", MadeUp.Line("Farmer carry", null, ("kg", "24"))) with { Warmup = true }));

        yield return Of("A movement that the catalogue of the athlete no longer has", MadeUp.Session(At, MadeUp.FreeForm("Footing"), MadeUp.Renfo("1", MadeUp.Line("Ring row", "8"), MadeUp.Line("Push-up", "8"))), without: "Push-up");
        yield return Of("A lift that the catalogue of the athlete no longer has", MadeUp.Session(At, MadeUp.Force("Deadlift", ("5", "100"))), without: "Deadlift");

        // How a movement is counted and loaded, with units that no movement of the seed has.
        string[]?[] implements = [null, [], ["barbell"], ["dumbbell"], ["kettlebell"], ["dumbbell", "box"], ["box"], ["wall-ball-target"]];
        QuantityUnit?[] units = [null, .. Enum.GetValues<QuantityUnit>().Select(u => (QuantityUnit?)u)];
        var kinds = implements.SelectMany(names => units.Select(unit => new MovementChoice(MadeUp.Id("A movement"), "A movement", false, "", unit, names))).ToList();
        yield return new("How movements are counted and loaded", new { kinds = kinds.Select(k => new { k.DefaultUnit, k.Implements }) }, () => kinds.Select(k => new { count = StepsFormModel.CountOf(k), load = StepsFormModel.LoadOf(k) }));
    }

    private static IEnumerable<(string Form, Session Session, int? Interval)> Forms()
    {
        var any = MadeUp.Line("Burpee", "1");
        yield return ("a Renfo", MadeUp.Session(At, MadeUp.Renfo("1", any)), null);
        yield return ("a For Time", MadeUp.Session(At, MadeUp.ForTime("12", "5:12", any)), null);
        yield return ("an EMOM in turn", MadeUp.Session(At, MadeUp.Emom("60", "10", "50", any)), 90);
    }

    private static Case Of(string name, Session session, string? without = null)
    {
        var choices = without is null ? Choices : new MovementChoices(MadeUp.AllMovements.Where(m => m.Name != without), MadeUp.Movements);
        var ids = session.Parts.SelectMany(p => p.Movements.Select(m => m.MovementId).Concat((p as StrengthPart)?.Sets.Select(s => s.MovementId) ?? [])).ToHashSet();
        var used = choices.All.Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.Name, m.DefaultUnit, m.Implements, m.IsRest, figure = FigurePictogram.SymbolOf(m.Name) });
        // The fields that the form of the site posts are left out: the app keeps the part.
        return new(name, new { session, choices = used }, () => Web.Pages.Sessions.SessionSteps.Of(session, choices,
            lift => lift.Name == "Deadlift" ? ("102.5", true) : ("", false), part => part.BenchmarkKey)?.Select(part => part with { Fields = [] }));
    }
}
