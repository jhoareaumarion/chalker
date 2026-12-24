using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The end of a run: <see cref="SessionRun.Finish"/>, from what was done at each step, by its index among
/// <see cref="SessionRun.Steps"/>. The scores are parts, as <see cref="SessionInput.Score"/> gives them. And what a run
/// says of a part and of a step: <see cref="SessionRun.Rounds"/> and <see cref="SessionRun.CanScale"/>.
/// </summary>
internal sealed class SessionRunFinish : Subject
{
    private const string Row = "Pendlay row";
    private const string Hold = "Plank";

    private static readonly DateTime At = new(2026, 12, 14, 18, 30, 0);
    private static readonly DateTime Started = new(2026, 12, 14, 18, 5, 59);
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 19, 10, 0, TimeSpan.Zero);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            // Made again for each case, as the end of a run changes the plan.
            Session Again() => MadeUp.Sessions().Single(s => s.Name == name).Session;
            var last = SessionRun.Steps(session).ToList().FindLastIndex(s => s.Kind != RunStepKind.Rest);
            yield return new($"{name}: its rounds and what can be scaled", new { session }, () => new
            {
                rounds = session.Parts.OrderBy(p => p.Position).Select(SessionRun.Rounds),
                scaled = SessionRun.Steps(session).Select(SessionRun.CanScale),
            });
            yield return Of($"{name}: as written", Again());
            yield return Of($"{name}: every number changed", Again(), (i, step) => new(step.Reps + 1, step.LoadKg + 2.5m, step.Seconds));
            yield return Of($"{name}: every other step", Again(), (i, step) => i % 2 == 0 ? AsPlanned(step) : null);
            yield return Of($"{name}: the last step only", Again(), (i, step) => i == last ? AsPlanned(step) : null);
        }

        // What makes a plan done otherwise.
        var row = MadeUp.Renfo("1", Sets(Row, 2, ("kg", "20")));
        yield return Of("Nothing done", Plan(row), (_, _) => null);
        yield return Of("A set without its load", Plan(row), (i, step) => new(step.Reps, i == 0 ? null : step.LoadKg));
        yield return Of("A set without its reps", Plan(row), (i, step) => new(i == 0 ? null : step.Reps, step.LoadKg));
        yield return Of("A set of no rep was not done", Plan(row), (i, step) => new(i == 0 ? 0 : step.Reps, step.LoadKg));
        yield return Of("Every set of no rep", Plan(row), (_, step) => new(0, step.LoadKg));
        yield return Of("A load given to a set planned without one", Plan(MadeUp.Renfo("1", Sets("Back squat", 2))), (i, step) => new(step.Reps, i == 0 ? 40 : 0));
        yield return Of("A carry planned without its load has a bell in each hand", Plan(MadeUp.Renfo("1", MadeUp.Line("Farmer carry", null), MadeUp.Line("Front rack hold", null))), (_, _) => new(null, 24, 41));
        yield return Of("A pair stays one, with its other quantities", Plan(MadeUp.Renfo("1", new LineFields(MadeUp.Movement("DB Row").Id, "10", [new("cm", "50"), new("kg", "22,5", Pair: true)]))), (_, _) => new(8, 25));
        yield return Of("Reps and loads over the most", Plan(row, Force(3)), (i, _) => new(i % 2 == 0 ? 5000 : 100, i % 2 == 0 ? 500.5m : 500));
        yield return Of("A load under 0", Plan(row, Force(2)), (_, step) => new(step.Reps, -2.5m));
        yield return Of("The seconds held, on a plan done as written and on another", Plan(MadeUp.Renfo("2", MadeUp.Line("Farmer carry", null, ("kg", "24")))), (i, step) => new(step.Reps, step.LoadKg, 30 + i));
        yield return Of("The seconds held, one round left out", Plan(MadeUp.Renfo("3", MadeUp.Line("Farmer carry", null, ("kg", "24")))), (i, step) => i == 1 ? null : new(step.Reps, step.LoadKg, 30 + i));
        var noted = Plan(row, row);
        SessionTextData.Set(noted, nameof(Session.Notes), "Après le repas");
        yield return Of("The notes stay", noted, (i, step) => i == 0 ? null : AsPlanned(step));
        var reminded = MadeUp.Plan(new(2026, 12, 14, 18, 5, 0), row);
        SessionTextData.Set(reminded, nameof(Session.RemindedBeforeAt), Now);
        yield return Of("Done at the time planned", reminded, (i, step) => i == 0 ? null : AsPlanned(step));
        yield return Of("Two parts, the first left out", Plan(row, MadeUp.FreeForm("Mobilité")), (i, step) => i < 2 ? null : AsPlanned(step));

        // Rounds that are not those of the plan.
        foreach (var (changes, times) in new[]
        {
            ("0=10", "3"), ("3=10", "3"), ("6=10", "3"), ("0=14 3=14 6=14", "3"), ("6=- 7=-", "3"), ("3=- 4=- 6=- 7=-", "3"), ("4=-", "3"), ("0=- 1=- 3=0", "3"), ("7=-", "3"), ("1=- 4=- 7=-", "3"),
            ("0=12 3=11 6=10 9=9 12=8 15=7", "6"), ("0=12 3=11 6=10 9=9 12=9", "5"), ("0=12 3=11 6=10 9=9 12=8", "5"), ("0=11", "10"),
        })
        {
            var asked = changes.Split(' ').Select(c => c.Split('=')).ToDictionary(c => int.Parse(c[0], null), c => c[1]);
            yield return Of($"A superset of {times} rounds, {changes}", Plan(Superset(times)), (i, step) =>
                !asked.TryGetValue(i, out var reps) ? AsPlanned(step) : reps == "-" ? null : new(int.Parse(reps, null), step.LoadKg));
        }

        yield return Of("A superset whose loads change", Plan(Superset("4")), (i, step) => new(step.Reps, step.LoadKg + (i < 6 ? 0 : 2.5m)));
        yield return Of("A superset whose holds have another load, or none", Plan(MadeUp.Renfo("3", MadeUp.Line("Farmer carry", null, ("kg", "24")), Sets(Row, 1))), (i, step) => new(step.Reps, i == 0 ? null : step.LoadKg));
        yield return Of("Rounds of one movement become sets", Plan(MadeUp.Renfo("3", Sets(Row, 1, ("kg", "20")), Rests(1))), (i, step) => new(i == 0 ? 10 : step.Reps, step.LoadKg));
        yield return Of("Rounds of one movement, one round done", Plan(MadeUp.Renfo("3", Sets(Row, 1, ("kg", "20")), Rests(1), Sets(Row, 1))), (i, step) => i < 3 ? AsPlanned(step) : null);
        yield return Of("Blocks of one movement each, partly done", Plan(Blocks(["3", "3"], [Sets(Row, 1), Rests(1), Sets(Hold, 1) with { Block = 1 }])), (i, step) => i == 0 ? null : AsPlanned(step));
        yield return Of("Blocks of one movement each, of two rounds", Plan(Blocks(["2", "2"], [Sets(Row, 1), Rests(1), Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Two blocks, the second done otherwise", Plan(Blocks(["3", "2"], [Sets(Row, 1), Sets(Hold, 1), Rests(1), Sets("Push-up", 1) with { Block = 1 }])), (i, step) => new(i > 8 ? 9 : step.Reps, step.LoadKg));
        yield return Of("Two blocks alike become one", Plan(Blocks(["2", "3"], [Sets(Row, 1), Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Two blocks alike, of more rounds than a Renfo without blocks has", Plan(Blocks(["6", "5"], [Sets(Row, 1), Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Two blocks alike, of ten rounds", Plan(Blocks(["6", "4"], [Sets(Row, 1), Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("More rounds alike than a block has", Plan(Blocks(["60", "41"], [Sets(Row, 1), Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("A superset with the rests of its rounds of several sets", Plan(MadeUp.Renfo("2", Sets(Row, 1), MadeUp.RestLine("1:00", "1:30", "2:00"), Sets(Hold, 1))), (i, step) => i == 9 ? null : AsPlanned(step));
        yield return Of("Rests that open a round, or follow one another", Plan(MadeUp.Renfo("2", Rests(1), Sets(Row, 1), Rests(1), Rests(1), Sets(Hold, 1))), (i, step) => i == 1 ? null : AsPlanned(step));
        yield return Of("A movement left out between two rests", Plan(MadeUp.Renfo("1", Sets(Row, 1), Rests(1), Sets(Hold, 1), Rests(1), Sets("Push-up", 1))), (i, step) => i == 2 ? null : AsPlanned(step));
        yield return Of("A rest without a time, told by its movement", Plan(MadeUp.Renfo("3", Sets(Row, 1), MadeUp.Line("Rest", null), Sets(Row, 1))), (i, step) => i == 0 ? null : AsPlanned(step));
        yield return Of("Rests without a time are not repeated", Plan(MadeUp.Renfo("3", Sets(Row, 1), MadeUp.Line("Rest", null))), (i, step) => new(10, step.LoadKg));
        yield return Of("By sets, a set left out", Plan(MadeUp.Renfo("1", Sets(Row, 3), Rests(3), Sets(Hold, 2))), (i, step) => i == 2 ? null : AsPlanned(step));
        yield return Of("A warm-up done otherwise stays one, with its warm-up sets", Plan(Superset("2") with { Warmup = true }, MadeUp.Renfo("1", Sets(Row, 1) with { Warmup = true, MoreSets = [new("12"), new("12", Warmup: true)] })), (_, step) => new(9, step.LoadKg));
        yield return Of("Rounds that differ by a warm-up set only", Plan(Blocks(["1", "1"], [Sets(Row, 1) with { Warmup = true }, Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Rounds that differ by a movement only", Plan(Blocks(["1", "1"], [Sets(Row, 1), Sets(Hold, 1), Sets("Push-up", 1) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Rounds that differ by a rest only", Plan(Blocks(["1", "1"], [Sets(Row, 1), MadeUp.RestLine("1:00"), Sets(Hold, 1), Sets(Row, 1) with { Block = 1 }, MadeUp.RestLine("1:30") with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Rounds that differ by a pair only", Plan(Blocks(["1", "1"], [new(MadeUp.Movement("DB Row").Id, "10", [new("kg", "20", Pair: true)], Block: 0), Sets(Hold, 1), new(MadeUp.Movement("DB Row").Id, "10", [new("kg", "20")], Block: 1), Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));
        yield return Of("Rounds that differ by the unit only", Plan(Blocks(["1", "1"], [Sets(Row, 1, ("m", "20")), Sets(Hold, 1), Sets(Row, 1, ("cal", "20")) with { Block = 1 }, Sets(Hold, 1) with { Block = 1 }])), (_, step) => new(9, step.LoadKg));

        // More than a part or a session holds.
        yield return Of("A movement of more sets than a line has", Plan(MadeUp.Renfo("3", Sets(Row, 14))), (i, step) => new(i == 0 ? 10 : step.Reps, step.LoadKg));
        yield return Of("More lines than a part has", Plan(MadeUp.Renfo("1", [.. Enumerable.Range(0, 15).Select(_ => Sets(Row, 2))])), (i, step) => new(step.Reps, step.LoadKg, Variant: i % 2 == 0 ? null : new(MadeUp.Movement("Ring row").Id, null)));
        yield return Of("A Force part of more sets than one holds", Plan(Force(8) with { Times = "3" }), (i, step) => new(i == 0 ? 4 : step.Reps, step.LoadKg));
        yield return Of("More parts than a session has", Plan([.. Enumerable.Repeat(Force(3) with { Times = "9" }, 6)]), (_, step) => new(4, step.LoadKg));
        yield return Of("As many parts as a session has", Plan([.. Enumerable.Repeat(Force(3) with { Times = "9" }, 5)]), (_, step) => new(4, step.LoadKg));

        yield return Of("One part more than a session has", Plan([.. Enumerable.Repeat(Force(3) with { Times = "9" }, 5), row]), (_, step) => new(4, step.LoadKg));
        yield return Of("A superset of as many lines as a part has", Plan(MadeUp.Renfo("5", Sets(Row, 1), Sets(Hold, 1), Sets("Push-up", 1))), (_, step) => new(step.Round, step.LoadKg));

        // The variants of a ladder.
        var ring = new RunVariant(MadeUp.Movement("Ring row").Id, null);
        var box = new RunVariant(MadeUp.Movement("Box jump").Id, 60);
        yield return Of("A variant between two sets of the planned movement", Plan(MadeUp.Renfo("1", Sets("Pull-up", 4, ("kg", "5")))), (i, step) => new(step.Reps, step.LoadKg, Variant: i is 1 or 2 ? ring : null));
        yield return Of("A variant on a box, of other reps, and without reps", Plan(MadeUp.Renfo("1", Sets("Pull-up", 3))), (i, step) => new(i switch { 0 => 5000, 1 => null, _ => 6 }, 10, Variant: box));
        yield return Of("A variant everywhere, as many sets and reps as planned", Plan(MadeUp.Renfo("3", Sets("Pull-up", 1), Sets(Row, 1))), (i, step) => new(step.Reps, step.LoadKg, Variant: i % 2 == 0 ? ring : null));
        yield return Of("A variant of a set without reps", Plan(MadeUp.Renfo("1", MadeUp.Line("Pull-up", null))), (_, _) => new(4, null, Variant: ring));

        // Force: failures, reserves, percentages, added sets.
        var force = MadeUp.Force("Back squat") with { Times = "2", Note = "Tempo", Sets = [new("5", "60", Warmup: true, Percent: "50"), new("3", "90", Percent: "75"), new("3", "100")] };
        yield return Of("A failed set", Plan(force), (i, step) => new(step.Reps, step.LoadKg, Failed: i == 2));
        yield return Of("Reps in reserve, over the most and under 0", Plan(force), (i, step) => new(step.Reps, step.LoadKg, RepsInReserve: i switch { 1 => 0, 2 => 5, 4 => 6, 5 => -1, _ => null }));
        yield return Of("The search of a first max stays one", Plan(force with { Times = "1", FirstPrSearch = true }), (i, step) => new(step.Reps, step.LoadKg, RepsInReserve: i == 1 ? 1 : null));
        yield return Of("A percentage follows its set when one before it is left out", Plan(force), (i, step) => i == 0 ? null : new(step.Reps, 95));
        yield return Of("A set without a load, nor reps", Plan(force), (_, _) => new(null, null));
        yield return Of("A Force part marked as a warm-up", Plan(force with { Warmup = true }), (_, _) => new(4, 40));
        var uncapped = Plan(force);
        SessionTextData.Set(uncapped.Parts[0], nameof(StrengthPart.CapSeconds), null);
        yield return Of("A Force part without a cap", uncapped, (_, _) => new(4, 40));
        RunExtra[] added = [new(1, new(3, 90, Failed: true)), new(1, new(3, 87.5m, RepsInReserve: 2)), new(5, new(2, 100))];
        yield return Of("Sets added after two steps", Plan(force), extras: added);
        yield return Of("Sets added after a step not done", Plan(force), (i, step) => i == 1 ? null : AsPlanned(step), added);
        yield return Of("A set added of no rep", Plan(force), extras: [new(1, new(0, 90))]);
        yield return Of("Added after a warm-up, a step of a Renfo, a rest, and none", Plan(force, Superset("2")), extras: [new(0, new(3, 90)), new(-1, new(3, 90)), new(6, new(3, 90)), new(8, new(3, 90)), new(99, new(3, 90))]);
        yield return Of("Ten sets are added, not more, those refused left out", Plan(force), extras: [new(0, new(1, 10)), .. Enumerable.Range(1, 11).Select(n => new RunExtra(2, new(n, 90)))]);

        // Rests between parts.
        foreach (var kept in new[] { "0,1", "0,2", "1,2", "1", "2" })
        {
            var one = MadeUp.Renfo("1", Sets(Row, 1));
            yield return Of($"Rests between three parts, {kept} done", Plan(MadeUp.Rest("0:30"), one, MadeUp.Rest("2:00"), one, MadeUp.Rest("1:00"), one, MadeUp.Rest("3:00")), (i, step) => kept.Contains($"{i}", StringComparison.Ordinal) ? new(10, null) : null);
        }

        yield return Of("Two rests in a row", Plan(row, MadeUp.Rest("2:00"), MadeUp.Rest("1:00"), row), (i, step) => new(9, step.LoadKg));
        yield return Of("A Renfo in words done several times", Plan(MadeUp.Renfo("3") with { Description = "Gainage", Warmup = true }, row), (i, step) => new(i == 0 ? null : 9, step.LoadKg));
        yield return Of("A Renfo with words and lines", Plan(Superset("2") with { Description = "Lent" }), (_, step) => new(9, step.LoadKg));

        // WODs and their scores.
        var wods = new Func<Session>(() =>
        {
            var plan = Plan(
                MadeUp.Amrap("14", null, null, MadeUp.Line("Run", null, ("m", "400")) with { BuyIn = true }, MadeUp.Line("Wall ball", "15", ("kg", "9")) with { MoreSets = [MadeUp.Set("10", ("kg", "6"))] }, MadeUp.RestLine("1:00", "0:30")) with { Times = "2", Description = "Au tableau" },
                MadeUp.ForTime("12", null, MadeUp.Line("Thruster", "21", ("kg", "43")), MadeUp.Line("Pull-up", "21") with { Block = 1 }) with { BlockRounds = ["3", "2"] },
                MadeUp.ForTime(null, null, MadeUp.Line("Run", null, ("m", "2000"))),
                MadeUp.Emom("60", "12", null, MadeUp.Line("Burpee", "8") with { Interval = "0:30" }, new(MadeUp.Movement("DB Row").Id, "10", [new("cm", "50"), new("kg", "20", Pair: true)], Interval: "0:30")),
                row);
            foreach (var part in plan.Parts)
            {
                SessionTextData.Set(part, nameof(SessionPart.SourceKind), PartSource.Image);
                SessionTextData.Set(part, nameof(SessionPart.SourceText), "Lu au tableau");
            }

            SessionTextData.Set(plan.Parts[1], nameof(SessionPart.BenchmarkKey), "fran");
            SessionTextData.Set(plan.Parts[1], nameof(SessionPart.BenchmarkVersion), BenchmarkLevel.Scaled);
            return plan;
        });
        SessionPart[] scores = [Placed(new AmrapPart("Not read", 1, 6, 4, [0, 4, 0]), 0), Placed(ForTimePart.Capped("Not read", 1, 38), 1), Placed(ForTimePart.Finished(null, null, 512), 2), Placed(new EmomPart(null, 1, 1, 113), 3)];
        yield return Of("Four WODs, done as written", wods(), scores: scores);
        yield return Of("Four WODs, the Renfo done otherwise", wods(), (i, step) => new(i > 3 ? 9 : null, step.LoadKg), scores: scores);
        yield return Of("A WOD done without its score", wods(), scores: scores[..3]);
        yield return Of("A WOD with the score of another type", wods(), scores: [Placed(new EmomPart(null, 60, 10, 50), 0), .. scores[1..]]);
        yield return Of("A WOD whose score is empty", wods(), scores: [Placed(new AmrapPart(null, 1, null, null), 0), .. scores[1..]]);
        yield return Of("A WOD that is not done needs no score", wods(), (i, step) => i == 1 ? null : AsPlanned(step), scores: [scores[0], .. scores[2..]]);
        yield return Of("The score of a WOD that is not done is not read", wods(), (i, step) => i == 1 ? null : AsPlanned(step), scores: scores);
    }

    private static SessionPart Placed(SessionPart part, short position)
    {
        SessionTextData.Set(part, nameof(SessionPart.Position), position);
        return part;
    }

    /// <summary>What was done at the step of an index.</summary>
    private sealed record DoneAt(int Step, RunResult Result);

    private static Case Of(string name, Session session, Func<int, RunStep, RunResult?>? done = null, RunExtra[]? extras = null, SessionPart[]? scores = null)
    {
        var results = SessionRun.Steps(session).Select((step, i) => (Step: i, Result: step.Kind == RunStepKind.Rest ? null : (done ?? ((_, s) => AsPlanned(s)))(i, step)))
            .Where(d => d.Result is not null).Select(d => new DoneAt(d.Step, d.Result!)).ToList();
        extras ??= [];
        // A ready-made session has its scores when it is done; a plan is given some.
        scores ??= [.. session.Parts.Where(SessionRun.IsWod).Select(part => part.HasScore ? part : Placed(part switch
        {
            AmrapPart => new AmrapPart(null, 60, 5, 3),
            ForTimePart => ForTimePart.Finished(null, null, 300),
            _ => new EmomPart(null, 60, 10, 50),
        }, part.Position))];
        return new(name, new { session, results, extras, scores }, () =>
        {
            var finished = SessionRun.Finish(session, results.ToDictionary(r => r.Step, r => r.Result), Started, Now, extras, scores.ToDictionary(s => (int)s.Position));
            return new { finished, session = finished ? session : null };
        });
    }

    private static RunResult AsPlanned(RunStep step) => new(step.Reps, step.LoadKg);

    private static Session Plan(params PartFields[] parts) => MadeUp.Plan(At, parts);

    private static PartFields Superset(string times) =>
        MadeUp.Renfo(times, MadeUp.Line(Row, "12", ("kg", "20")), MadeUp.Line(Hold, null, ("s", "30")), MadeUp.RestLine("1:30"));

    /// <summary>The lines are in the first block unless they say another.</summary>
    private static PartFields Blocks(string[] rounds, LineFields[] lines) => MadeUp.Renfo("1", lines) with { BlockRounds = rounds };

    private static PartFields Force(int sets) => MadeUp.Force("Back squat", [.. Enumerable.Repeat(("5", "82,5"), sets)]);

    private static LineFields Sets(string movement, int count, params (string Unit, string Value)[] quantities) =>
        MadeUp.Line(movement, "12", quantities) with { MoreSets = [.. Enumerable.Repeat(MadeUp.Set("12", quantities), count - 1)] };

    private static LineFields Rests(int count) => MadeUp.RestLine([.. Enumerable.Repeat("1:00", count)]);
}
