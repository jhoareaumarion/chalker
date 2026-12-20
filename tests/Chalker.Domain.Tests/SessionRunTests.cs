namespace Chalker.Domain.Tests;

// #265, ADR 0032: a planned session as the steps to do.
public class SessionRunTests
{
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Hold = Guid.NewGuid();
    private static readonly Guid Rest = Guid.NewGuid();

    internal static Session Plan(params PartFields[] parts)
    {
        var now = new DateTime(2026, 12, 5, 18, 30, 0);
        var (input, errors) = SessionInput.Validate(now, null, parts, now, planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, new DateTimeOffset(now, TimeSpan.Zero));
    }

    internal static PartFields Superset(string times = "3") => new(PartType.Accessory, null, Times: times, Movements:
    [
        new LineFields(Row, "12", [new QuantityFields("kg", "20")]),
        new LineFields(Hold, null, [new QuantityFields("s", "30")]),
        new LineFields(Rest, "1:30", IsRest: true),
    ]);

    [Fact]
    public void A_part_done_several_times_repeats_its_round_without_a_closing_rest()
    {
        var steps = SessionRun.Steps(Plan(Superset()));

        Assert.Equal(
            [RunStepKind.Set, RunStepKind.Timed, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Timed, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Timed],
            steps.Select(s => s.Kind));
        Assert.Equal([1, 1, 1, 2, 2, 2, 3, 3], steps.Select(s => s.Round));
        Assert.Equal((12, 20m, true), (steps[0].Reps, steps[0].LoadKg, steps[0].Loadable));
        Assert.Equal(30, steps[1].Seconds);
    }

    // #561: a rest line runs like any line, each of its sets in turn every round, and none closes the last round.
    [Fact]
    public void Each_set_of_a_rest_line_is_a_rest_of_every_round()
    {
        var steps = SessionRun.Steps(Plan(new PartFields(PartType.Accessory, null, Times: "2", Movements:
        [
            new LineFields(Row, "12", [new QuantityFields("kg", "20")]),
            new LineFields(Rest, "1:00", IsRest: true, MoreSets: [new("1:30"), new("2:00")]),
        ])));

        Assert.Equal(
            [(RunStepKind.Set, 1, null), (RunStepKind.Rest, 1, 60), (RunStepKind.Rest, 1, 90), (RunStepKind.Rest, 1, 120), (RunStepKind.Set, 2, (int?)null)],
            steps.Select(s => (s.Kind, s.Round, s.Seconds)));
    }

    private static LineFields SetsOf(Guid movement, int count) =>
        new(movement, "12", MoreSets: [.. Enumerable.Repeat(new LineSetFields("12"), count - 1)]);

    private static LineFields RestsOf(int count) =>
        new(Rest, "1:00", IsRest: true, MoreSets: [.. Enumerable.Repeat(new LineSetFields("1:00"), count - 1)]);

    private static string Order(params LineFields[] lines) => string.Concat(SessionRun.Steps(Plan(new PartFields(PartType.Accessory, null, Movements: lines)))
        .Select(s => s.Kind == RunStepKind.Rest ? "-" : s.MovementId == Row ? "R" : "H"));

    // #811: by sets, a rest is taken after each set of the movement it follows, whatever the sets of the others.
    [Theory]
    [InlineData(3, 4, "R-R-R-H-H-H-H")]
    [InlineData(4, 3, "R-R-R-R-H-H-H")]
    [InlineData(1, 4, "R-H-H-H-H")]
    public void By_sets_every_movement_ends_before_the_next_one_starts_with_a_rest_after_each_set(int first, int second, string order)
    {
        var most = Math.Max(first, second);

        Assert.Equal(order, Order(SetsOf(Row, first), RestsOf(most), SetsOf(Hold, second), RestsOf(most)));
    }

    // #811: « après chaque série »: a rest said once, under the movements, is that of all of them.
    [Fact]
    public void By_sets_a_rest_is_that_of_every_movement_above_it()
    {
        Assert.Equal("R-R-R-H-H", Order(SetsOf(Row, 3), SetsOf(Hold, 2), RestsOf(3)));
    }

    // #811: the same movements as a superset go round by round.
    [Fact]
    public void In_a_superset_every_round_goes_through_the_movements()
    {
        var steps = SessionRun.Steps(Plan(new PartFields(PartType.Accessory, null, Times: "3", Movements: [SetsOf(Row, 1), SetsOf(Hold, 1), RestsOf(1)])));

        Assert.Equal("RH-RH-RH", string.Concat(steps.Select(s => s.Kind == RunStepKind.Rest ? "-" : s.MovementId == Row ? "R" : "H")));
        Assert.Equal([1, 1, 1, 2, 2, 2, 3, 3], steps.Select(s => s.Round));
    }

    // #561: a run of a plan not done as written keeps every set of a rest line it keeps.
    [Fact]
    public void A_rest_line_kept_by_a_run_keeps_all_its_sets()
    {
        var plan = Plan(new PartFields(PartType.Accessory, null, Times: "2", Movements:
        [
            new LineFields(Row, "12", [new QuantityFields("kg", "20")]),
            new LineFields(Rest, "1:00", IsRest: true, MoreSets: [new("1:30"), new("2:00")]),
            new LineFields(Hold, null, [new QuantityFields("s", "30")]),
        ]));
        var results = All(plan);
        results.Remove(results.Keys.Max());

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        var lines = Assert.Single(plan.Parts).Lines();
        Assert.Equal(3, lines.Count);
        Assert.Equal([(short?)60, 90, 120], lines[1].Select(s => s.RestSeconds));
        Assert.Equal(Rest, lines[1][0].MovementId);
    }

    // 45 s a set, its time for an effort, and the rests.
    [Fact]
    public void Each_step_has_its_planned_time()
    {
        var steps = SessionRun.Steps(Plan(Superset("2")));

        Assert.Equal([45, 30, 90, 45, 30], steps.Select(s => s.Cost));
    }

    [Fact]
    public void A_force_part_shares_its_cap_between_its_sets_and_a_text_part_is_one_step()
    {
        var steps = SessionRun.Steps(Plan(
            new PartFields(PartType.Strength, null, Lifts: [Row], Sets: [new SetFields("5", "80"), new SetFields("5", "80")], CapMinutes: "10"),
            new PartFields(PartType.FreeForm, "Mobilité")));

        Assert.Equal([RunStepKind.Set, RunStepKind.Set, RunStepKind.Free], steps.Select(s => s.Kind));
        Assert.Equal([300, 300, 0], steps.Select(s => s.Cost));
    }

    private static readonly DateTime Started = new(2026, 12, 5, 18, 5, 0);

    [Fact]
    public void A_rest_stands_between_two_parts_on_the_page_only()
    {
        var plan = Plan(Superset(), Superset());

        var paced = SessionRun.Paced(plan).ToList();

        Assert.Equal(300, Assert.Single(SessionRun.Paced(plan, 300), s => s.BetweenParts).Seconds);
        var rest = Assert.Single(paced, s => s.BetweenParts);
        Assert.Equal((RunStepKind.Rest, 120, 120), (rest.Kind, rest.Seconds, rest.Cost));
        Assert.Equal(paced.IndexOf(rest) + 1, paced.IndexOf(paced.First(s => s.Part != rest.Part)));
        Assert.Equal(SessionRun.Steps(plan).Select(s => (s.Kind, s.MovementId, s.Round)), paced.Where(s => !s.BetweenParts).Select(s => (s.Kind, s.MovementId, s.Round)));
    }

    private static Dictionary<int, RunResult> All(Session plan) => SessionRun.Steps(plan)
        .Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest)
        .ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg));

    // #322
    [Fact]
    public void The_sets_as_planned_are_kept_when_the_plan_is_done()
    {
        var plan = Plan(Superset());
        var results = All(plan);
        results[0] = new RunResult(10, 17.5m);
        results.Remove(6);

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        Assert.Equal(Enumerable.Range(0, 6), plan.PlannedSets.Select(s => s.Position));
        Assert.Equal([12, null, 12, null, 12, null], plan.PlannedSets.Select(s => (int?)s.Reps));
        Assert.Equal([20m, null, 20m, null, 20m, null], plan.PlannedSets.Select(s => s.LoadKg));
        Assert.Equal([null, 30, null, 30, null, 30], plan.PlannedSets.Select(s => s.Seconds));
    }

    // #266: done as written, the plan only stops being one.
    [Fact]
    public void A_plan_done_as_written_keeps_its_structure()
    {
        var plan = Plan(Superset());
        var part = plan.Parts[0];

        Assert.True(SessionRun.Finish(plan, All(plan), Started, DateTimeOffset.UnixEpoch));

        Assert.False(plan.IsPlanned);
        Assert.Equal((new DateOnly(2026, 12, 5), new TimeOnly(18, 5)), (plan.PerformedOn, plan.PerformedAt));
        Assert.Same(part, Assert.Single(plan.Parts));
        Assert.Equal(3, part.Times);
        Assert.Equal(6, plan.PlannedSets.Count);
    }

    [Fact]
    public void Otherwise_each_line_holds_the_sets_done_and_the_part_is_done_once()
    {
        var plan = Plan(Superset());
        var results = All(plan);
        results[0] = new RunResult(10, 17.5m);
        results.Remove(6);

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        var part = Assert.Single(plan.Parts);
        Assert.Equal(1, part.Times);
        var lines = part.Lines();
        Assert.Equal([(short?)10, 12], lines[0].Select(s => s.Reps));
        Assert.Equal([17.5m, 20m], lines[0].Select(s => s.Quantities.Single().Value));
        Assert.Equal(3, lines[1].Count);
        Assert.Equal(2, lines.Count);
    }

    [Fact]
    public void A_part_with_nothing_done_is_left_out_and_a_run_of_nothing_saves_nothing()
    {
        var plan = Plan(Superset("1"), new PartFields(PartType.FreeForm, "Mobilité"));
        var results = All(plan);

        Assert.False(SessionRun.Finish(plan, new Dictionary<int, RunResult>(), Started, DateTimeOffset.UnixEpoch));
        Assert.True(plan.IsPlanned);

        Assert.True(SessionRun.Finish(plan, results.Where(r => r.Key == results.Keys.Max()).ToDictionary(), Started, DateTimeOffset.UnixEpoch));
        Assert.IsType<FreeFormPart>(Assert.Single(plan.Parts));
    }

    [Fact]
    public void A_force_part_done_twice_keeps_every_set_done()
    {
        var plan = Plan(new PartFields(PartType.Strength, null, Lifts: [Row], Sets: [new SetFields("5", "80")], CapMinutes: "10", Times: "2"));

        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(5, 80m), [1] = new(3, 85m) }, Started, DateTimeOffset.UnixEpoch));

        var force = Assert.IsType<StrengthPart>(Assert.Single(plan.Parts));
        Assert.Equal([(5, 80m), (3, 85m)], force.Sets.Select(s => ((int)s.Reps, s.LoadKg)));
    }

    // #745: the % prescribed stays with its set; the load is the one lifted.
    [Fact]
    public void A_force_part_done_keeps_the_percent_it_was_planned_at_and_the_load_lifted()
    {
        var plan = Plan(new PartFields(PartType.Strength, null, Lifts: [Row], Sets: [new SetFields("5", "90", Percent: "75"), new SetFields("5", "90", Percent: "75"), new SetFields("3", "100")], CapMinutes: "10"));

        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(5, 90m), [1] = new(4, 87.5m), [2] = new(3, 100m) }, Started, DateTimeOffset.UnixEpoch));

        var force = Assert.IsType<StrengthPart>(Assert.Single(plan.Parts));
        Assert.Equal([((short?)75, 90m), (75, 87.5m), (null, 100m)], force.Sets.OrderBy(s => s.Position).Select(s => (s.PrescribedPercent, s.LoadKg)));
    }

    // #268: the warm-up is planned as its ten minutes, whatever the number of its sets.
    [Fact]
    public void The_sets_of_a_warm_up_share_its_ten_minutes()
    {
        var plan = Plan(new PartFields(PartType.Accessory, null, Warmup: true, Movements:
        [
            new LineFields(Row, "12"),
            new LineFields(Hold, null, [new QuantityFields("s", "60")]),
            new LineFields(Row, "12"),
        ]));

        Assert.Equal([270, 60, 270], SessionRun.Steps(plan).Select(s => s.Cost));
    }
}
