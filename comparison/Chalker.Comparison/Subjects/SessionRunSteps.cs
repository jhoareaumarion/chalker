using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The steps of a run, and the same with the rests that its page adds: <see cref="SessionRun.Steps"/> and
/// <see cref="SessionRun.Paced"/>. A step gives its part, its line and its Force set by their position. What a run records
/// at its end is another subject.
/// </summary>
internal sealed class SessionRunSteps : Subject
{
    private const string Row = "Pendlay row";
    private const string Hold = "Plank";

    private static readonly DateTime At = new(2026, 12, 14, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session);
        }

        yield return Of("A session without a part", Changed(Plan(MadeUp.FreeForm("Mobilité")), s => s.Parts.Clear()));

        // Rounds and rest lines.
        yield return Of("A superset of three rounds, without a closing rest", Plan(Superset("3")));
        yield return Of("Each set of a rest line is a rest of every round, and all those that close are left out",
            Plan(MadeUp.Renfo("2", Sets(Row, 1), MadeUp.RestLine("1:00", "1:30", "2:00"))));
        yield return Of("Two rest lines close the last round", Plan(MadeUp.Renfo("2", Sets(Row, 1), Rests(1), MadeUp.RestLine("0:30"))));
        yield return Of("A rest line comes first", Plan(MadeUp.Renfo("2", MadeUp.RestLine("0:45", "0:50"), Sets(Row, 2))));
        yield return Of("A part of rests only keeps its first one", Plan(MadeUp.Renfo("3", MadeUp.RestLine("1:00", "1:30")) with { Description = "Respirer" }));
        yield return Of("A superset of several sets a round takes its rests in turn", Plan(MadeUp.Renfo("2", Sets(Row, 3), Rests(3), Sets(Hold, 2))));
        yield return Of("A rest without a time, told by its movement", Plan(MadeUp.Renfo("2", Sets(Row, 1), MadeUp.Line("Rest", null))));
        yield return Of("Rests without a time, by sets", Plan(MadeUp.Renfo("1", Sets(Row, 2), MadeUp.Line("Rest", null) with { MoreSets = [MadeUp.Set(null)] }, Sets(Hold, 1))));
        yield return Of("A rest line of which one set has no time", Changed(Plan(MadeUp.Renfo("2", MadeUp.RestLine("1:00", "1:30"), Sets(Row, 1))), s => Set(s.Parts[0].Movements[1], nameof(PartMovement.RestSeconds), null)));

        // By sets: « R » the sets of a movement, « H » those of another, « - » a rest.
        foreach (var (order, lines) in new (string, LineFields[])[]
        {
            ("R-R-R-H-H-H-H", [Sets(Row, 3), Rests(4), Sets(Hold, 4), Rests(4)]),
            ("R-R-R-R-H-H-H", [Sets(Row, 4), Rests(4), Sets(Hold, 3), Rests(4)]),
            ("R-H-H-H-H", [Sets(Row, 1), Rests(4), Sets(Hold, 4), Rests(4)]),
            ("R-R-R-H-H", [Sets(Row, 3), Sets(Hold, 2), Rests(3)]),
            ("R-R-HHHH, the rests of the first movement only", [Sets(Row, 2), Rests(2), Sets(Hold, 4)]),
            ("RRRRH-H, the rests are those of the second movement", [Sets(Row, 4), Sets(Hold, 2), Rests(2)]),
            ("RRR--HHHH, as many rests as no movement has sets", [Sets(Row, 3), Rests(2), Sets(Hold, 4)]),
            ("RRR-HH, a single rest", [Sets(Row, 3), Rests(1), Sets(Hold, 2)]),
            ("R-H, a single rest after a single set", [Sets(Row, 1), Rests(1), Sets(Hold, 1)]),
            ("R-R-R-H-H-RRRR, the rests of two movements, then one with more sets", [Sets(Row, 3), Sets(Hold, 2), Rests(3), Sets(Row, 4)]),
            ("R-R-R-H-H-H-H, with more rests under the second movement", [Sets(Row, 3), Rests(4), Sets(Hold, 4), Rests(5)]),
            ("--R-R, rests before and after", [Rests(2), Sets(Row, 2), Rests(2)]),
            ("R-R---H, two rest lines", [Sets(Row, 2), Rests(2), Rests(2), Sets(Hold, 1)]),
        })
        {
            yield return Of($"By sets, {order}", Plan(MadeUp.Renfo("1", lines)));
        }

        yield return Of("Blocks: by sets in the one done once, in turn in the other, the rounds counted on",
            Plan(new PartFields(PartType.Accessory, null, BlockRounds: ["1", "2"], Movements:
                [Sets(Row, 2) with { Block = 0 }, Rests(2) with { Block = 0 }, Sets(Hold, 2) with { Block = 1 }, Rests(2) with { Block = 1 }])));
        yield return Of("The rests of a block are not compared with the sets of another",
            Plan(new PartFields(PartType.Accessory, null, BlockRounds: ["1", "1"], Movements:
                [Sets(Row, 3) with { Block = 0 }, Rests(2) with { Block = 0 }, Sets(Hold, 2) with { Block = 1 }])));

        // What a set asks for.
        yield return Of("Times in seconds and minutes, rounded down", Plan(MadeUp.Renfo("1",
            MadeUp.Line("Row erg", null, ("min", "1,5")), MadeUp.Line("Row erg", null, ("min", "0,33")), MadeUp.Line(Hold, null, ("s", "30,99")),
            MadeUp.Line(Hold, null, ("s", "0,5")), MadeUp.Line("Row erg", null, ("min", "2"), ("s", "20")), MadeUp.Line("Row erg", "3", ("min", "1")))));
        yield return Of("Every quantity, in any order", Plan(MadeUp.Renfo("1",
            MadeUp.Line("Row erg", null, ("cm", "50"), ("m", "500"), ("cal/h", "900"), ("cal", "12,5"), ("kg", "0,25")), MadeUp.Line("Row erg", "10", ("min", "1"), ("m", "250")))));
        yield return Of("The holds that take a load, and what makes them something else", Plan(MadeUp.Renfo("1",
            MadeUp.Line("Farmer carry", null), MadeUp.Line("Front rack hold", null), MadeUp.Line("Overhead hold", null, ("kg", "40")),
            MadeUp.Line("Farmer carry", null, ("kg", "24")), MadeUp.Line("Farmer carry", "4"), MadeUp.Line("Farmer carry", null, ("m", "40")),
            MadeUp.Line("Farmer carry", null, ("kg", "24"), ("m", "40")), MadeUp.Line("Farmer carry", null, ("s", "20")), MadeUp.Line("Farmer carry", null, ("kg", "24"), ("s", "20")), MadeUp.Line(Hold, null))));
        yield return Of("A lift and another movement without a load", Plan(MadeUp.Renfo("1", MadeUp.Line("Back squat", "5"), MadeUp.Line("Push-up", "10"))));
        yield return Of("A text that has lines", Changed(Plan(MadeUp.FreeForm("Au choix"), MadeUp.Renfo("2", MadeUp.Line("Farmer carry", null), MadeUp.Line("Push-up", "10"))),
            s => s.Parts[0].Movements.AddRange(s.Parts[1].Movements)));

        // Movements that are not those of the seed.
        yield return Of("Movements that are not loaded", Changed(Plan(MadeUp.Renfo("2", MadeUp.Line("Farmer carry", null, ("kg", "24")), MadeUp.Line("Back squat", "5"), MadeUp.RestLine("1:00"), MadeUp.Line("Rest", null)), MadeUp.Force("Clean", ("2", "70"))), s =>
        {
            foreach (var line in s.Parts[0].Movements)
            {
                Set(line, nameof(PartMovement.MovementId), MadeUp.Id("Not loaded: " + line.Movement!.Name));
                Set(line, nameof(PartMovement.Movement), null);
            }

            var set = ((StrengthPart)s.Parts[1]).Sets[0];
            Set(set, nameof(StrengthSet.MovementId), MadeUp.Id("Not loaded: Clean"));
            Set(set, nameof(StrengthSet.Lift), null);
        }));
        var added = MadeUp.WithId(Movement.AddedBy(MadeUp.Id("The athlete who added a movement"), "Rest", false, MadeUp.Created), "A Rest added by an athlete");
        yield return Of("A movement that an athlete named Rest", Changed(Plan(MadeUp.Renfo("2", Sets(Row, 1), MadeUp.Line("Rest", null))), s =>
        {
            Set(s.Parts[0].Movements[1], nameof(PartMovement.MovementId), added.Id);
            Set(s.Parts[0].Movements[1], nameof(PartMovement.Movement), added);
        }), added: [added]);

        // The warm-up and its ten minutes.
        yield return Of("The sets of a warm-up share what its timed steps leave, rounded down", Plan(Warmup("1", Sets(Row, 1), MadeUp.Line(Hold, null, ("s", "61")), Sets(Row, 1))));
        yield return Of("The rests of a warm-up are timed too", Plan(Warmup("3", Sets(Row, 1), Sets("Push-up", 1), MadeUp.RestLine("0:35"))));
        yield return Of("A warm-up whose timed steps take the ten minutes, then more", Plan(
            Warmup("1", MadeUp.Line("Row erg", null, ("min", "10")), Sets(Row, 1)), Warmup("1", MadeUp.Line("Row erg", null, ("min", "12")), Sets(Row, 1))));
        yield return Of("A warm-up of timed steps only", Plan(Warmup("2", MadeUp.Line("Row erg", null, ("min", "2")))));

        // Force and WODs.
        yield return Of("A Force part shares its cap between the sets of one time, rounded down", Plan(Force("5", 8) with { Times = "2" }));
        yield return Of("A Force part of before the caps", Changed(Plan(Force("20", 2)), NoCap), rests: [new(0, [90])]);
        yield return Of("A Force part without a set", Changed(Plan(Superset("1"), Force("20", 2), Superset("2")), s => ((StrengthPart)s.Parts[1]).Sets.Clear()));
        yield return Of("WODs without a cap, or done several times", Plan(
            MadeUp.Amrap("14", null, null, MadeUp.Line("Pull-up", "10")) with { Times = "3" }, MadeUp.ForTime(null, null, MadeUp.Line("Run", null, ("m", "2000"))),
            MadeUp.ForTime("12", null, MadeUp.Line("Run", null, ("m", "400"))) with { Times = "2" }, MadeUp.Emom("90", "8", null, MadeUp.Line("Burpee", "5")) with { Times = "2" }));

        // The rests between the parts.
        var parts = new[] { Superset("2"), Force("20", 2), MadeUp.FreeForm("Mobilité") };
        yield return Of("The rest chosen by the athlete between two parts", Plan(parts), restSeconds: 300);
        yield return Of("No rest between two parts", Plan(parts), restSeconds: 0);
        yield return Of("The rests planned between parts, two in a row being one", Plan(
            MadeUp.Rest("0:30"), Superset("2"), MadeUp.Rest("1:00"), MadeUp.Rest("2:15"), Force("20", 2), MadeUp.FreeForm("Mobilité"), MadeUp.Rest("4:00")), restSeconds: 100);
        yield return Of("The rests on each side of a part without a step", Changed(Plan(
            Superset("1"), MadeUp.Rest("1:00"), Force("20", 2), MadeUp.Rest("2:00"), Superset("1")), s => ((StrengthPart)s.Parts[2]).Sets.Clear()));
        yield return Of("A rest of no time planned between two parts", Changed(Plan(Superset("1"), MadeUp.Rest("1:00"), Superset("1")), s => Set(s.Parts[1], nameof(RestPart.RestSeconds), (short)0)));
        yield return Of("A session of a rest only", Changed(Plan(MadeUp.Rest("5:00"), MadeUp.FreeForm("Mobilité")), s => s.Parts.RemoveAt(1)));

        // Two parts are the same one when they are the same object, not when they hold the same.
        yield return Of("Two parts of the same id and the same place", Changed(Plan(Superset("1"), Superset("1")), s =>
        {
            s.Parts.ForEach(p => MadeUp.WithId(p, "The same part"));
            Set(s.Parts[1], nameof(SessionPart.Position), (short)0);
        }));

        // The rests between the sets of a Force part: the cap holds them.
        yield return Of("Rests between the sets of two Force parts, and none for a third", Plan(Force("20", 3), Force("20", 4), Force("20", 2)), rests: [new(0, [90, 180]), new(1, [120, 120, 121])]);
        yield return Of("No rest in the list: a set is still a set's time at least", Plan(Force("1", 3)), rests: [new(0, [])]);
        yield return Of("The rests leave each set 44, 45 and 46 seconds", Plan(Force("4", 2), Force("4", 2), Force("4", 2)), rests: [new(0, [151]), new(1, [150]), new(2, [148])]);
        yield return Of("The rests take more than the cap", Plan(Force("2", 3)), rests: [new(0, [180, 180])]);
        yield return Of("As many rests as sets, then more", Plan(Force("20", 2), Force("20", 2)), rests: [new(0, [60, 70]), new(1, [60, 70, 80])]);
        yield return Of("Rests between the sets of a Force part done twice", Plan(Force("20", 2) with { Times = "2" }), rests: [new(0, [60, 70, 80])]);
    }

    /// <summary>The rests given for the Force part of a position; a part without them has none.</summary>
    private sealed record PartRests(int Position, IReadOnlyList<int> Rests);

    /// <param name="name">What the case shows.</param>
    /// <param name="session">The session to run.</param>
    /// <param name="restSeconds">The rest between two parts; null to leave the one by default.</param>
    /// <param name="rests">The rests between the sets of Force parts; null to give no function.</param>
    /// <param name="added">Movements that the tests of the app do not have.</param>
    private static Case Of(string name, Session session, int? restSeconds = null, PartRests[]? rests = null, Movement[]? added = null) =>
        new(name, new { session, restSeconds, rests, added = added ?? [] }, () =>
        {
            Func<StrengthPart, IReadOnlyList<int>?>? forceRests = rests is null ? null : part => rests.FirstOrDefault(r => r.Position == part.Position)?.Rests;
            var paced = restSeconds is { } seconds ? SessionRun.Paced(session, seconds, forceRests) : SessionRun.Paced(session, forceRests: forceRests);
            return new { steps = SessionRun.Steps(session).Select(Told), paced = paced.Select(Told) };
        });

    /// <summary>Every property of the record, by its name.</summary>
    private static object Told(RunStep step) => new
    {
        part = step.Part.Position,
        step.Kind,
        step.Round,
        step.Cost,
        step.MovementId,
        step.Movement,
        step.Reps,
        step.LoadKg,
        step.Loadable,
        step.Seconds,
        step.Others,
        line = step.Line is { } line ? new { line.Position, line.SetPosition } : null,
        force = step.Force?.Position,
        step.Pair,
        step.BetweenParts,
        step.MaxSeconds,
        step.BetweenSets,
    };

    private static Session Plan(params PartFields[] parts) => MadeUp.Plan(At, parts);

    private static PartFields Superset(string times) =>
        MadeUp.Renfo(times, MadeUp.Line(Row, "12", ("kg", "20")), MadeUp.Line(Hold, null, ("s", "30")), MadeUp.RestLine("1:30"));

    private static PartFields Warmup(string times, params LineFields[] lines) => MadeUp.Renfo(times, lines) with { Warmup = true };

    private static PartFields Force(string capMinutes, int sets) =>
        MadeUp.Force("Back squat", [.. Enumerable.Repeat(("5", "82,5"), sets)]) with { CapMinutes = capMinutes };

    private static LineFields Sets(string movement, int count) =>
        MadeUp.Line(movement, "12") with { MoreSets = [.. Enumerable.Repeat(MadeUp.Set("12"), count - 1)] };

    private static LineFields Rests(int count) => MadeUp.RestLine([.. Enumerable.Repeat("1:00", count)]);

    private static void NoCap(Session session) => Set(session.Parts[0], nameof(StrengthPart.CapSeconds), null);

    /// <summary>What the form of the site refuses, and the database may hold.</summary>
    private static Session Changed(Session session, Action<Session> change)
    {
        change(session);
        return session;
    }

    private static void Set(object entity, string property, object? value) =>
        entity.GetType().GetProperty(property)!.DeclaringType!.GetProperty(property)!.SetValue(entity, value);
}
