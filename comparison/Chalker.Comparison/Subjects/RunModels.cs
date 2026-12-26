using System.Reflection;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What the page of a run works out: the parts with their letters, their steps and what they need, the plates of each bar,
/// the ladders, the search of a first max, what a WOD asks, an adjustment, and the scores posted. Its private members read
/// no database.
/// </summary>
internal sealed class RunModels : Subject
{
    private static readonly DateTime At = new(2026, 12, 14, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        yield return new("Constants", new { rule = "constants" }, () => new
        {
            RunModel.Bars,
            searchRests = RunModel.SearchRests.Split(',').Select(s => int.Parse(s, null)),
            codes = Enum.GetValues<NightSuggestion>().Where(k => k != NightSuggestion.None).Select(RunModel.Code),
        });

        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Show(name, session, 120);
            foreach (var kind in new[] { NightSuggestion.Lighten, NightSuggestion.Recover, NightSuggestion.LightenWod })
            {
                // Made again, as an adjustment changes the plan.
                yield return Adjust($"{name}: {kind}", MadeUp.Sessions().Single(s => s.Name == name).Session, kind);
            }
        }

        var row = MadeUp.Renfo("3", MadeUp.Line("Pendlay row", "12", ("kg", "50")), MadeUp.RestLine("1:30"));
        var warmup = MadeUp.Renfo("1", MadeUp.Line("Ring row", "10")) with { Warmup = true };
        yield return Show("Two warm-ups, and the letters of the others", Plan(warmup, row, warmup, MadeUp.FreeForm("Mobilité"), MadeUp.Rest("2:00"), row), 60);
        yield return Adjust("Two warm-ups replaced", Plan(warmup, row, warmup, MadeUp.FreeForm("Mobilité"), MadeUp.Rest("2:00"), row with { Times = "2" }), NightSuggestion.Recover);
        yield return Show("Every ladder", Plan([.. MadeUp.Movements.All.Where(m => m.Ladder is not null).Chunk(PartMovement.MaxPerPart).Take(SessionInput.MaxParts)
            .Select(some => MadeUp.Renfo("1", [.. some.Select(m => MadeUp.Line(m.Name, "10"))]))]), 60);
        yield return Show("The same loads twice on the bar, and a set without a load", Plan(MadeUp.Force("Back squat", ("5", "82,5"), ("5", "60"), ("5", "82,5"), ("1", "33")), MadeUp.Renfo("1", MadeUp.Line("Back squat", "5"), MadeUp.Line("DB Row", "5", ("kg", "20")))), 60);

        // The search of a first max, by the pattern of the lift, and what is not a set of it.
        foreach (var lift in new[] { "Back squat", "Deadlift", "Bench press", "Hip thrust", "Power clean" })
        {
            yield return Show($"The search of a first max: {lift}", Plan(Search(lift)), 60);
        }

        yield return Show("A Force part that is no search", Plan(Search("Bench press") with { FirstPrSearch = false }), 60);

        // The rests of the Force parts of the app: a PR attempt, a Renfo proposed for the lift, a lift out of the seed.
        var attempt = MadeUp.Force("Deadlift") with { Sets = [new("5", "100", Warmup: true), new("1", "160"), new("1", "165"), new("1", "170")] };
        yield return Show("A PR attempt", Plan(attempt, row), 60);
        var proposed = Plan(MadeUp.Force("Back squat", ("5", "80"), ("5", "80")), MadeUp.Force("Deadlift", ("5", "80"), ("5", "80")));
        proposed.PlanForLifts([MadeUp.Movement("Back squat").Id]);
        yield return Show("A Renfo proposed for one of its lifts", proposed, 60);

        // What a WOD asks.
        var burpee = MadeUp.Line("Burpee", "10");
        var bike = MadeUp.Line("Row erg", null, ("cal", "15"));
        var ball = MadeUp.Line("Wall ball", "15", ("kg", "9")) with { MoreSets = [MadeUp.Set("12", ("kg", "9")), MadeUp.Set("9", ("kg", "9"))] };
        PartFields[] wods =
        [
            MadeUp.Amrap("12", null, null, burpee, bike, MadeUp.Line("Run", null, ("m", "400"))),
            MadeUp.Amrap("12", null, null, burpee with { BuyIn = true }, bike),
            MadeUp.Amrap("12", null, null, MadeUp.Line("Burpee", null)),
            MadeUp.Amrap("12", null, null, ball, ball with { MoreSets = [MadeUp.Set("12")] }) with { Times = "2" },
            MadeUp.Amrap("12", null, null) with { Description = "Au tableau" },
            MadeUp.ForTime("12", null, burpee, bike),
            MadeUp.ForTime(null, null, burpee),
            MadeUp.Emom("60", "10", null, burpee, bike) with { Times = "2" },
            MadeUp.Emom("60", "10", null) with { Description = "Au tableau" },
        ];
        yield return Show("Every WOD", Plan(wods), 60);
        var fran = Plan(MadeUp.Emom("60", "10", null, burpee), MadeUp.Amrap("20", null, null, burpee));
        foreach (var part in fran.Parts)
        {
            SessionTextData.Set(part, nameof(SessionPart.BenchmarkKey), "test");
        }

        yield return Show("The result of a benchmark starts empty", fran, 60);

        // The scores, right and wrong.
        var plan = Plan([warmup, .. wods]);
        yield return Scores("Every score", plan, [
            new() { Rounds = "5", LastRoundState = "partial", LastRound = ["10", "3"] }, new() { Rounds = "5", LastRoundState = "full" }, new() { Rounds = "0", ExtraReps = "87" },
            new() { Rounds = "2", LastRoundState = "partial", LastRound = [" 4 "] }, new() { Rounds = "5", ExtraReps = "12" },
            new() { Outcome = "capped", RepsMissing = "38" }, new() { Outcome = "finished", TimeMin = "4", TimeSec = "48" }, new() { TotalReps = "113" }, new() { TotalReps = "1" }]);
        yield return Scores("No score", plan, []);
        yield return Scores("Every score is wrong", plan, [
            new() { Rounds = "x", LastRoundState = "partial", LastRound = ["11", "16", "1"] }, new() { Rounds = "1", LastRoundState = "partial", LastRound = [null, "16"] }, new() { Rounds = "0", ExtraReps = "x" },
            new() { Rounds = "2", LastRoundState = "partial", LastRound = ["1,5"] }, new() { Rounds = "0", ExtraReps = "0" },
            new() { Outcome = "finished", TimeMin = "12", TimeSec = "1" }, new() { Outcome = "finished", TimeMin = "1", TimeSec = "60" }, new() { TotalReps = "0" }, new() { TotalReps = "" }]);
        yield return Scores("Other mistakes", plan, [
            new() { Rounds = "1", LastRoundState = "?", ExtraReps = "3" }, new() { Rounds = "1", LastRoundState = "partial" }, new() { Rounds = "0", ExtraReps = "" },
            new() { Rounds = "2" }, new() { Rounds = "", ExtraReps = "" },
            new() { Outcome = "capped", RepsMissing = "0" }, new() { Outcome = "finished", TimeMin = "0", TimeSec = "0" }, new() { TotalReps = "100000" }, new() { TotalReps = "x" }]);
        yield return Scores("Only the WODs done are read, once each", plan, [], [0, 0, 6, 6, 7, 99, -1]);

        yield return new("What a tile counts", new { rule = "countOf", tiles = Enum.GetValues<QuantityUnit>().Select(u => new { name = "Row erg", count = 15, unit = (QuantityUnit?)u }).Append(new { name = "Burpee", count = 9, unit = (QuantityUnit?)null }) },
            () => Enum.GetValues<QuantityUnit>().Select(u => RunModel.CountOf(new("Row erg", 15, u))).Append(RunModel.CountOf(new("Burpee", 9, null))));
    }

    private static Session Plan(params PartFields[] parts) => MadeUp.Plan(At, parts);

    private static PartFields Search(string lift) => MadeUp.Force(lift) with { FirstPrSearch = true, Sets = [new("10", "20", Warmup: true), new("3", "25", Warmup: true), new("3", "25"), new("2", "30")] };

    // The database, the clock and the watches are not read by what is asked here.
    private static RunModel Page() => new(null!, null!, null!, null!, null!, MadeUp.Movements, MadeUp.Skills, SessionTextData.Words(true), null!, SessionTextData.Texts<Web.Resources.Sessions>());

    private static object? Call(RunModel page, string method, params object?[] arguments) =>
        typeof(RunModel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, arguments);

    private static Case Show(string name, Session session, int restSeconds) => new(name, new { rule = "show", session, restSeconds }, () =>
    {
        var page = Page();
        Call(page, "Show", session, restSeconds);
        return new
        {
            blocks = page.Blocks.Select(b => new
            {
                part = b.Part.Position,
                letter = b.Letter?.ToString(),
                rests = b.Steps.Select(s => s.Kind == RunStepKind.Rest ? s.Seconds : null),
                b.Equipment,
                adds = b.Steps.Select(s => page.SearchAdds(s)?.Split(',').Select(kg => decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture))),
                ladders = b.Steps.Select(s => page.Ladder(s)?.Select(m => m.Name)),
                loads = page.BarbellLoads(b.Steps),
            }),
            page.SetRests,
            plates = RunModel.Bars.Select(bar => page.Plates[bar]),
            wods = page.Wods.Select(w => new { part = w.Block.Part.Position, w.Index, w.Tiles, w.Sum, w.SetRounds }),
        };
    });

    private static Case Adjust(string name, Session session, NightSuggestion kind) => new(name, new { rule = "adjust", session, kind }, () =>
    {
        var page = Page();
        Call(page, "Adjust", session, kind);
        return new { session, changes = page.Changes.Select(c => new { part = c.Part.Position, c.MovementId, c.What, c.From, c.To }), page.Replaced };
    });

    private static Case Scores(string name, Session session, RunModel.ScoreInput[] typed, int[]? steps = null)
    {
        // The first part is a warm-up, of one step.
        var scores = typed.Select((score, i) => new { position = i + 1, score }).ToList();
        int[] done = steps ?? [.. Enumerable.Range(0, SessionRun.Steps(session).Count)];
        return new(name, new { rule = "scores", session, done, scores }, () =>
        {
            var answer = Call(Page(), "Scores", session, done, scores.ToDictionary(s => s.position, s => s.score))!;
            var scored = (Dictionary<int, SessionPart>)answer.GetType().GetField("Item1")!.GetValue(answer)!;
            return new { scored = scored.OrderBy(s => s.Key).Select(s => new { position = s.Key, part = s.Value }), refused = answer.GetType().GetField("Item2")!.GetValue(answer) };
        });
    }
}

/// <summary>The texts of a run that the app copies, by their key. Those that only the app has are listed in its tests.</summary>
internal sealed class RunTexts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        var texts = SessionTextData.Texts<Web.Resources.Sessions>();
        foreach (var file in new[] { "run", "sessionErrors" })
        {
            using var copied = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "app", "src", "texts", file + ".fr.json")));
            string[] keys = [.. copied.RootElement.EnumerateObject().Select(t => t.Name).Where(key => !texts[key].ResourceNotFound)];
            yield return new(file, new { file, keys }, () => keys.Select(key => texts[key].Value));
        }
    }
}
