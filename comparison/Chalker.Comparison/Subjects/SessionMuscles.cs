using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The muscles a session worked (ADR 0020): <see cref="Domain.SessionMuscles"/>. The effort of a set is made up from what
/// the rule gives it, so that a wrong reps or load shows; the real one is in <see cref="SessionMap"/>.
/// </summary>
internal sealed class SessionMuscles : Subject
{
    private static readonly DateTime At = new(2026, 12, 12, 18, 30, 0);
    private static readonly Dictionary<Guid, SeedMovement?> Seeds = MadeUp.AllMovements.ToDictionary(m => m.Id, m => MadeUp.Movements.Find(m.NameKey));

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No part");
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, [.. session.Parts], effort: null);
            yield return Of($"{name}, every set of the same effort", [.. session.Parts], effort: 1);
        }

        yield return Of("Four hard sets", MadeUp.Force("Strict press", Sets(4)));
        yield return Of("Two lifts that work the same muscle", MadeUp.Force("Clean", Sets(4)), MadeUp.Force("Strict press", Sets(4)));
        yield return Of("A Force part done twice", MadeUp.Force("Strict press", Sets(3)) with { Times = "2" });
        yield return Of("Easy sets", [.. Parts(MadeUp.Force("Clean", Sets(4)))], effort: 0.25m);
        yield return Of("Sets of no effort", [.. Parts(MadeUp.Force("Clean", Sets(4)))], effort: 0);
        yield return Of("A warm-up set, a failed set and another", MadeUp.Force("Strict press") with { Sets = [new("5", "40", Warmup: true), new("5", "41"), new("3", "50", Failed: true)] });
        yield return Of("A Force part of warm-up", MadeUp.Force("Strict press", Sets(5)) with { Warmup = true });

        yield return Of("A Renfo of warm-up", MadeUp.Renfo("1", MadeUp.Line("Air squat", "10")) with { Warmup = true });
        yield return Of("A line of warm-up in a Renfo", MadeUp.Renfo("5", MadeUp.Line("Air squat", "10") with { Warmup = true }, MadeUp.Line("Push-up", "10")));
        yield return Of("A set of warm-up in a line of a Renfo", MadeUp.Renfo("2", MadeUp.Line("Air squat", "10") with { Warmup = true, MoreSets = [MadeUp.Set("12"), MadeUp.Set("14")] }));
        yield return Of("A Renfo with a movement on two lines", MadeUp.Renfo("2", MadeUp.Line("Air squat", "10"), MadeUp.Line("Push-up", "10"), MadeUp.Line("Air squat", "20")));
        yield return Of("A load beside a distance, a load of two bells and no load", MadeUp.Renfo("1",
            MadeUp.Line("Farmer carry", null, ("m", "40"), ("kg", "24")),
            new LineFields(MadeUp.Movement("DB Bench press").Id, "12", [new("kg", "22,5", Pair: true)]),
            MadeUp.Line("Air squat", "10")));

        // ADR 0028: a WOD cannot be a warm-up; a flag it kept from before counts for nothing.
        yield return Of("A WOD flagged as a warm-up", MadeUp.Amrap("20", "1", "0", MadeUp.Line("Air squat", "10") with { Warmup = true }) with { Warmup = true });
        yield return Of("A WOD shared between two movements and a rest", MadeUp.Amrap("20", "1", "0", MadeUp.Line("Pull-up", "10"), MadeUp.Line("Air squat", "10"), MadeUp.RestLine("1:00")));
        yield return Of("A WOD of a rest only", MadeUp.Amrap("20", "1", "0", MadeUp.RestLine("1:00")) with { Description = "Au tableau" }, MadeUp.Renfo("1", MadeUp.Line("Air squat", "10")));
        yield return Of("A WOD with a movement on three lines, of different efforts", MadeUp.Amrap("21", "1", "0", MadeUp.Line("Thruster", "10", ("kg", "40")), MadeUp.Line("Pull-up", "9"), MadeUp.Line("Thruster", "7", ("kg", "50")), MadeUp.Line("Thruster", "3", ("kg", "60"))));
        yield return Of("A WOD done three times", MadeUp.Amrap("7", "1", "0", MadeUp.Line("Air squat", "10"), MadeUp.Line("Push-up", "10")) with { Times = "3" });
        yield return Of("A For Time finished before its cap", MadeUp.ForTime("20", "7:13", MadeUp.Line("Air squat", "100")));
        yield return Of("A For Time stopped by its cap counts its cap", MadeUp.ForTime("20", null, MadeUp.Line("Air squat", "100")) with { Outcome = ForTimeOutcome.Capped, RepsMissing = "5" });
        yield return Of("A For Time planned without a cap gives scores of 0", [.. MadeUp.Plan(At, MadeUp.ForTime(null, null, MadeUp.Line("Air squat", "100"))).Parts], effort: 1);
        yield return Of("An EMOM of 90 seconds", MadeUp.Emom("90", "7", "50", MadeUp.Line("Air squat", "10")));

        // Six times 5/6 is 4.99...98 and three times 5/3 is 5.00...01.
        yield return Of("Shares that add up to just under 5", [.. Parts(Thirds("5", 6))], effort: 1);
        yield return Of("Shares that add up to just over 5", [.. Parts(Thirds("10", 3))], effort: 1);

        yield return Levels("No score", []);
        yield return Levels("Scores of 0", new() { ["quads"] = 0, ["glutes"] = 0 });
        yield return Levels("On each threshold and just under", new()
        {
            ["forearms"] = 5,
            ["quads"] = 4.99m,
            ["biceps"] = 3,
            ["glutes"] = 2.99m,
            ["calves"] = 1,
            ["abs"] = 0.99m,
            ["lats"] = 50,
            ["pecs"] = 4.999999m,
            ["delts"] = 0.999999m,
        });
        yield return Levels("Rounded to 6 decimals", new()
        {
            ["quads"] = 4.9999995m,
            ["glutes"] = 4.99999949m,
            ["lats"] = 2.9999995m,
            ["traps"] = 2.99999949m,
            ["pecs"] = 0.9999995m,
            ["delts"] = 0.99999949m,
        });
        yield return Levels("A half goes to the even decimal", new() { ["quads"] = 5.0000005m, ["glutes"] = 5.0000015m, ["lats"] = 3.0000005m, ["traps"] = 1.0000005m, ["pecs"] = 1.0000015m },
            new(Principal: 5.000001m, Secondary: 3.000001m, Support: 1.000001m));
        yield return Levels("A muscle that the map does not have", new() { ["neck"] = 9 });
    }

    private static PartFields[] Thirds(string minutes, int times) =>
        [.. Enumerable.Repeat(MadeUp.Amrap(minutes, "1", "0", MadeUp.Line("Air squat", "10"), MadeUp.Line("Push-up", "10"), MadeUp.Line("Run", null, ("m", "100"))), times)];

    private static (string, string)[] Sets(int count) => [.. Enumerable.Repeat(("5", "40"), count)];

    private static List<SessionPart> Parts(params PartFields[] parts) => MadeUp.Session(At, parts).Parts;

    private static Case Of(string name, params PartFields[] parts) => Of(name, parts.Length == 0 ? [] : [.. Parts(parts)], effort: null);

    private static Case Of(string name, SessionPart[] parts, decimal? effort)
    {
        decimal Effort(Guid movementId, int? reps, decimal? loadKg) => effort ?? (reps ?? 7) * (loadKg ?? 3) / 100;
        static MuscleLevels? LevelsOf(Guid id) => Seeds[id]?.Muscles;
        static bool IsRest(Guid id) => Seeds[id]?.IsRest == true;

        object Result(bool skipWarmups) => new
        {
            levels = Domain.SessionMuscles.Of(parts, LevelsOf, IsRest, Effort, skipWarmups),
            scores = Domain.SessionMuscles.Scores(parts, LevelsOf, IsRest, Effort, skipWarmups),
            work = Domain.SessionMuscles.Work(parts, LevelsOf, IsRest, Effort, skipWarmups),
        };
        return new(name, new { parts, effort, muscles = MovementCatalogue.Muscles }, () => new { withoutWarmups = Result(true), withWarmups = Result(false) });
    }

    private static Case Levels(string name, Dictionary<string, decimal> scores, MuscleThresholds? thresholds = null)
    {
        thresholds ??= Domain.SessionMuscles.Thresholds;
        return new($"Levels: {name}", new { scores, thresholds, muscles = MovementCatalogue.Muscles }, () => new { levels = Domain.SessionMuscles.Levels(scores, thresholds) });
    }
}
