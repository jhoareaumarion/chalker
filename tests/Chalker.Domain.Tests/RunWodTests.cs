namespace Chalker.Domain.Tests;

// #650, ADR 0049: a planned WOD is one step of the run, and keeps its type with the score asked at the end.
public class RunWodTests
{
    private static readonly Guid WallBall = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly DateTime Started = new(2026, 12, 5, 18, 5, 0);

    private static PartFields Amrap() => new(PartType.Amrap, null, DurationMinutes: "14", Movements:
    [
        new LineFields(WallBall, "15", [new QuantityFields("kg", "9")]),
        new LineFields(Burpee, "10"),
        new LineFields(Row, null, [new QuantityFields("cal", "15")]),
    ]);

    private static PartFields ForTime() => new(PartType.ForTime, "21-15-9 thrusters, pull-ups", CapMinutes: "12");

    private static PartFields Emom() => new(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", Movements: [new LineFields(Burpee, "5"), new LineFields(WallBall, "6")]);

    private static PartFields Renfo() => new(PartType.Accessory, null, Movements: [new LineFields(Row, "12", [new QuantityFields("kg", "20")])]);

    private static Dictionary<int, RunResult> All(Session plan) => SessionRun.Steps(plan)
        .Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest)
        .ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg));

    private static SessionPart Scored(SessionPart planned, PartFields score)
    {
        var (part, errors) = SessionInput.Score(planned, score);
        Assert.Empty(errors);
        return part!;
    }

    [Fact]
    public void A_wod_part_is_one_step_whatever_its_lines_planned_for_its_duration_cap_or_intervals()
    {
        var plan = SessionRunTests.Plan(Amrap(), ForTime(), Emom() with { Times = "2" });

        var steps = SessionRun.Steps(plan);

        Assert.Equal([RunStepKind.Wod, RunStepKind.Wod, RunStepKind.Wod], steps.Select(s => s.Kind));
        Assert.Equal([840, 720, 1200], steps.Select(s => s.Cost));
        Assert.All(steps, s => Assert.Null(s.MovementId));
    }

    [Fact]
    public void A_wod_done_as_written_keeps_its_part_with_its_score_and_no_planned_sets()
    {
        var plan = SessionRunTests.Plan(Amrap(), Renfo());
        var amrap = plan.Parts[0];
        var score = Scored(amrap, new PartFields(null, null, Rounds: "6", FullRound: false, Movements: [new(Guid.Empty, LastRound: "12"), new(Guid.Empty)]));

        Assert.True(SessionRun.Finish(plan, All(plan), Started, DateTimeOffset.UnixEpoch, scores: new Dictionary<int, SessionPart> { [0] = score }));

        Assert.False(plan.IsPlanned);
        var done = Assert.IsType<AmrapPart>(plan.Parts.Single(p => p.Position == 0));
        Assert.Same(amrap, done);
        Assert.Equal((840, (int?)6, (int?)12), (done.DurationSeconds, done.Rounds, done.ExtraReps));
        Assert.Equal([12, 0, 0], done.LastRoundReps!);
        Assert.Equal(3, done.Lines().Count);
        // Only the Renfo's set is kept as planned.
        Assert.Equal([Row], plan.PlannedSets.Select(s => s.MovementId));
    }

    [Fact]
    public void A_wod_of_a_run_that_differed_keeps_its_type_prescription_lines_and_mark_with_its_score()
    {
        var fran = new Benchmark("fran", "Fran", PartType.ForTime, []);
        var plan = SessionRunTests.Plan(ForTime() with { Times = "2" }, Renfo(), Emom());
        plan.Parts[0].MarkAttempt(fran, BenchmarkLevel.Rx);
        var results = All(plan);
        results[1] = new RunResult(10, 17.5m);
        var scores = new Dictionary<int, SessionPart>
        {
            [0] = Scored(plan.Parts[0], new PartFields(null, null, Outcome: ForTimeOutcome.Capped, RepsMissing: "38")),
            [2] = Scored(plan.Parts[2], new PartFields(null, null, TotalReps: "113")),
        };

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch, scores: scores));

        var parts = plan.Parts.OrderBy(p => p.Position).ToList();
        var forTime = Assert.IsType<ForTimePart>(parts[0]);
        Assert.Equal((720, (ForTimeOutcome?)ForTimeOutcome.Capped, (int?)38, (short)2), (forTime.TimeCapSeconds, forTime.Outcome, forTime.RepsMissing, forTime.Times));
        Assert.Equal(("21-15-9 thrusters, pull-ups", "fran", (BenchmarkLevel?)BenchmarkLevel.Rx), (forTime.Description, forTime.BenchmarkKey, forTime.BenchmarkVersion));
        var emom = Assert.IsType<EmomPart>(parts[2]);
        Assert.Equal((60, 10, (int?)113), (emom.IntervalSeconds, emom.IntervalCount, emom.TotalReps));
        Assert.Equal([(Burpee, (short?)5), (WallBall, (short?)6)], emom.Lines().Select(l => (l[0].MovementId, l[0].Reps)));
        Assert.Equal([Row], plan.PlannedSets.Select(s => s.MovementId));
    }

    [Fact]
    public void A_wod_done_without_its_score_saves_nothing_and_one_not_done_needs_none()
    {
        var plan = SessionRunTests.Plan(Amrap(), Renfo());
        var results = All(plan);

        Assert.False(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));
        Assert.False(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch, scores: new Dictionary<int, SessionPart> { [0] = new EmomPart(null, 60, 10, 50) }));
        Assert.True(plan.IsPlanned);

        results.Remove(0);
        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));
        Assert.IsType<AccessoryPart>(Assert.Single(plan.Parts));
    }

    [Fact]
    public void The_score_of_a_run_is_checked_under_the_rules_of_the_form()
    {
        var plan = SessionRunTests.Plan(Amrap(), ForTime(), Emom());
        var (amrap, forTime, emom) = (plan.Parts[0], plan.Parts[1], plan.Parts[2]);

        Assert.Equal([SessionError.ScoreRequired], SessionInput.Score(amrap, new PartFields(null, null, FullRound: false)).Errors.Select(e => e.Code));
        var over = Assert.Single(SessionInput.Score(amrap, new PartFields(null, null, Rounds: "6", FullRound: false, Movements: [new(Guid.Empty), new(Guid.Empty), new(Guid.Empty, LastRound: "16")])).Errors);
        Assert.Equal((SessionError.LastRoundOverCount, (int?)2), (over.Code, over.Line));
        Assert.Equal(6, Assert.IsType<AmrapPart>(Scored(amrap, new PartFields(null, null, Rounds: "6", FullRound: true))).Rounds);

        Assert.Equal([SessionError.TimeRequired], SessionInput.Score(forTime, new PartFields(null, null, Outcome: ForTimeOutcome.Finished)).Errors.Select(e => e.Code));
        Assert.Equal([SessionError.TimeOverCap], SessionInput.Score(forTime, new PartFields(null, null, Outcome: ForTimeOutcome.Finished, TimeMinutes: "12", TimeSeconds: "01")).Errors.Select(e => e.Code));
        Assert.Equal(288, Assert.IsType<ForTimePart>(Scored(forTime, new PartFields(null, null, Outcome: ForTimeOutcome.Finished, TimeMinutes: "4", TimeSeconds: "48"))).TimeSeconds);

        // The EMOM's result starts as the sum of its sets, as in the form (#520).
        Assert.Equal(11, SessionInput.SumOfSets(SessionInput.PlannedFields(emom)));
        Assert.Equal(11, Assert.IsType<EmomPart>(Scored(emom, new PartFields(null, null))).TotalReps);
        Assert.Equal([SessionError.TotalRepsInvalid], SessionInput.Score(emom, new PartFields(null, null, TotalReps: "0")).Errors.Select(e => e.Code));
    }
}
