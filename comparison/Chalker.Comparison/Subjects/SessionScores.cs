using Chalker.Domain;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>What the lines of a part count, as typed, and the score of a part of a plan.</summary>
internal sealed class SessionScores : Subject
{
    private static readonly DateTime At = new(2026, 12, 12, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, lines, times) in Lines())
        {
            yield return new("Counted: " + name, new { lines, times }, () =>
            {
                var (rounds, counts) = SessionInput.RoundCounts(lines);
                return new
                {
                    rounds,
                    counts,
                    sets = lines.Select(SessionInput.SetCounts),
                    lines = lines.Select(SessionInput.LineCount),
                    units = lines.Select(SessionInput.LineUnit),
                    sum = SessionInput.SumOfSets(new(PartType.Emom, null, Movements: lines, Times: times)),
                };
            });
        }

        foreach (var (extraReps, counts) in new (int, int[])[] { (0, [5, 10]), (-1, [5]), (4, [5, 10]), (5, [5, 10]), (12, [5, 0, 10]), (15, [5, 10]), (16, [5, 10]), (0, []), (1, []) })
        {
            yield return new($"Spread: {extraReps} over {string.Join(", ", counts)}", new { extraReps, counts }, () => new { spread = SessionInput.Spread(extraReps, counts) });
        }

        foreach (var (name, plan) in Plans())
        {
            var planned = Plan(At, plan).Parts[0];
            yield return new("Planned: " + name, new { planned }, () => SessionInput.PlannedFields(planned));
            foreach (var (scoreName, score) in Scores(planned))
            {
                yield return new($"Scored: {name}, {scoreName}", new { planned, score }, () =>
                {
                    var (scored, errors) = SessionInput.Score(planned, score);
                    return new { scored, errors };
                });
            }
        }
    }

    private static IEnumerable<(string Name, LineFields[] Lines, string? Times)> Lines()
    {
        var burpee = Line("Burpee", "10");
        var row = Line("Row erg", null, ("cal", "12,5"));
        yield return ("nothing", [], null);
        yield return ("reps", [burpee, Line("Air squat", " 15 ")], "2");
        yield return ("wrong reps", [Line("Burpee", "x"), Line("Burpee", "0"), Line("Burpee", "1000"), Line("Burpee", null), burpee], "11");
        yield return ("calories, rounded", [row, Line("Row erg", null, ("cal", "0,5")), Line("Row erg", null, ("cal", "1,5")), Line("Row erg", null, ("cal", "13,5"))], "3");
        yield return ("metres and seconds", [Line("Run", null, ("m", "400")), Line("Plank", null, ("s", "30")), Line("Run", null, ("km", "1,5")), Line("Row erg", null, ("min", "2"))], null);
        yield return ("reps and quantities", [Line("Thruster", "9", ("kg", "43")), Line("Box jump", "8", ("cm", "60")), Line("Row erg", "2", ("m", "500"))], "x");
        yield return ("a wrong value, a unit that is unknown, a blank value", [Line("Row erg", null, ("cal", "x")), Line("Row erg", null, ("lb", "5")), Line("Row erg", null, ("cal", " ")), Line("Row erg", null, ("m", "0"))], null);
        yield return ("two units", [Line("Row erg", null, ("m", "200"), ("cal", "10")), Line("Row erg", null, ("s", "30"), ("cal", "10"))], null);
        yield return ("a rest and a buy-in", [RestLine("1:00"), burpee with { BuyIn = true }, burpee], null);
        yield return ("sets of every movement", [burpee with { MoreSets = [Set("8"), Set("6")] }, row with { MoreSets = [Set("5"), Set(null, ("cal", "9")), Set("3")] }, RestLine("1:00")], "2");
        yield return ("sets of one movement", [burpee with { MoreSets = [Set("8"), Set("6")] }, row], null);
        yield return ("sets of which some count nothing", [burpee with { MoreSets = [Set(null), Set("6")] }, row with { MoreSets = [Set("x")] }], null);
        yield return ("sets, beside a movement that counts nothing", [burpee with { MoreSets = [Set("8")] }, Line("Run", null)], null);
    }

    private static IEnumerable<(string Name, PartFields Plan)> Plans()
    {
        var burpee = Line("Burpee", "10");
        yield return ("an AMRAP", Amrap("12", null, null, burpee, RestLine("1:00"), Line("Row erg", null, ("cal", "12,50"))) with { Times = "2" });
        yield return ("an AMRAP with a buy-in", Amrap("12", null, null, Line("Run", null, ("m", "400")) with { BuyIn = true }, burpee) with { DurationSeconds = "30" });
        yield return ("an AMRAP in words", Amrap("12", null, null) with { Description = "Au tableau" });
        yield return ("an AMRAP of sets", Amrap("12", null, null, burpee with { MoreSets = [Set("8", ("kg", "20")), Set("6")] }));
        yield return ("a For Time", ForTime("12", null, Line("DB Row", "10", ("kg", "22,5")) with { Quantities = [new("cm", "50"), new("kg", "22,5", Pair: true)] }));
        yield return ("a For Time in blocks, without a cap", ForTime(null, null, burpee, Line("Push-up", "5") with { Block = 1 }) with { BlockRounds = ["3", "2"] });
        yield return ("an EMOM", Emom("90", "8", null, burpee) with { Times = "2" });
        yield return ("an EMOM that counts nothing", Emom("60", "10", null, Line("Burpee", null)));
    }

    private static IEnumerable<(string Name, PartFields Score)> Scores(SessionPart planned)
    {
        var none = new PartFields(PartType.FreeForm, "Not read", DurationMinutes: "x", CapMinutes: "1", IntervalSeconds: "x", Times: "x");
        yield return ("nothing", none);
        if (planned is AmrapPart)
        {
            yield return ("rounds and reps", none with { Rounds = "4", ExtraReps = "3" });
            yield return ("a full round", none with { Rounds = "4", FullRound = true });
            yield return ("by movement", none with { Rounds = "4", FullRound = false, Movements = [new(Guid.Empty, "99", LastRound: "7")] });
            yield return ("by movement, wrong", none with { Rounds = "4", FullRound = false, Movements = [new(Guid.Empty, LastRound: "11"), new(Guid.Empty, LastRound: "2"), new(Guid.Empty, LastRound: "x"), new(Guid.Empty, LastRound: "x")] });
        }
        else if (planned is ForTimePart)
        {
            yield return ("finished", none with { Outcome = ForTimeOutcome.Finished, TimeMinutes = "11", TimeSeconds = "59" });
            yield return ("finished over 12 minutes", none with { Outcome = ForTimeOutcome.Finished, TimeMinutes = "12", TimeSeconds = "01" });
            yield return ("capped", none with { Outcome = ForTimeOutcome.Capped, RepsMissing = "5" });
            yield return ("capped, in reps done", none with { Outcome = ForTimeOutcome.Capped, RepsAtCap = "5" });
        }
        else
        {
            yield return ("a total", none with { TotalReps = "77" });
            yield return ("a wrong total", none with { TotalReps = "0" });
        }
    }
}
