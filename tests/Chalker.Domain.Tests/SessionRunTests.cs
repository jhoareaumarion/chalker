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

        Assert.Equal("1: R12 r60-r90-r120 H | 1: R12", Told(Assert.Single(plan.Parts)));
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
        var plan = Plan(new PartFields(PartType.Accessory, null, Times: "3", Movements: [new LineFields(Row, "12", [new QuantityFields("kg", "20")]), RestsOf(1)]));
        var results = All(plan);
        results[0] = new RunResult(10, 17.5m);

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        var part = Assert.Single(plan.Parts);
        Assert.Equal((1, null), (part.Times, part.BlockRounds));
        var line = Assert.Single(part.Lines());
        Assert.Equal([(short?)10, 12, 12], line.Select(s => s.Reps));
        Assert.Equal([17.5m, 20m, 20m], line.Select(s => s.Quantities.Single().Value));
    }

    /// <summary>The blocks of a Renfo: "1: R10 H r90 | 2: R12 H r90".</summary>
    private static string Told(SessionPart part) => string.Join(" | ", part.Blocks().Select(block => $"{block.Rounds}: " + string.Join(' ', block.Lines.Select(line =>
        string.Join('-', line.Select(set => set.RestSeconds is { } rest ? $"r{rest}" : (set.MovementId == Row ? "R" : "H") + set.Reps))))));

    // #824: a superset whose rounds are not those of the plan stays one, the rounds alike in one block.
    [Theory]
    [InlineData("0=10", "1: R10 H r90 | 2: R12 H r90")]
    [InlineData("3=10", "1: R12 H r90 | 1: R10 H r90 | 1: R12 H")]
    [InlineData("6=10", "2: R12 H r90 | 1: R10 H")]
    [InlineData("0=14 3=14 6=14", "3: R14 H r90")]
    [InlineData("6=- 7=-", "2: R12 H r90")]
    [InlineData("3=- 4=- 6=- 7=-", "1: R12 H")]
    [InlineData("4=-", "1: R12 H r90 | 1: R12 r90 | 1: R12 H")]
    [InlineData("0=- 1=- 3=0", "1: H r90 | 1: R12 H")]
    public void A_superset_done_otherwise_keeps_its_rounds_as_they_were_done(string changes, string told)
    {
        var plan = Plan(Superset());
        var results = All(plan);
        foreach (var change in changes.Split(' ').Select(c => c.Split('=')))
        {
            var step = int.Parse(change[0], System.Globalization.CultureInfo.InvariantCulture);
            if (change[1] == "-")
            {
                results.Remove(step);
            }
            else
            {
                results[step] = new RunResult(int.Parse(change[1], System.Globalization.CultureInfo.InvariantCulture), 20m);
            }
        }

        var done = SessionRun.Steps(plan).Select((step, i) => (step, i)).Where(x => results.TryGetValue(x.i, out var r) && r.Reps != 0)
            .Select(x => (x.step.MovementId, results[x.i].Reps)).ToList();

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        var part = Assert.Single(plan.Parts);
        Assert.Equal(told, Told(part));
        // One block is the Renfo of before, with its number of times.
        Assert.Equal(told.Contains('|', StringComparison.Ordinal), part.BlockRounds is not null);
        // Run again, it goes through the same sets in the same order; the loads and the muscles count them from there.
        Assert.Equal(done, SessionRun.Steps(plan).Where(s => s.Kind != RunStepKind.Rest).Select(s => (s.MovementId, s.Reps)));
    }

    // #824: six rounds that all differ would take 17 lines, over the 15 of a part.
    [Fact]
    public void A_superset_of_too_many_different_rounds_is_told_by_sets_and_loses_nothing()
    {
        var plan = Plan(Superset("6"));
        var results = All(plan);
        for (var round = 0; round < 6; round++)
        {
            results[round * 3] = new RunResult(12 - round, 20m);
        }

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        Assert.Equal("1: R12-R11-R10-R9-R8-R7 H-H-H-H-H-H", Told(Assert.Single(plan.Parts)));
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

    // #897, ADR 0061.
    [Fact]
    public void A_plan_has_no_duration_and_a_typed_one_is_never_overwritten_by_a_run()
    {
        var plan = Plan(Superset());
        var now = new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero);

        Assert.False(plan.TimeRun(600, now));
        Assert.Null(plan.DurationSeconds);

        Assert.True(SessionRun.Finish(plan, All(plan), Started, now));
        Assert.True(plan.TimeRun(3600, now));
        Assert.Equal((3600, DurationSource.Run), (plan.DurationSeconds, plan.DurationSource));
        Assert.True(plan.TimeRun(1800, now));
        Assert.Equal(1800, plan.DurationSeconds);

        Assert.True(plan.TypeDuration(1800, now));
        Assert.False(plan.TimeRun(900, now));
        Assert.Equal((1800, DurationSource.Typed), (plan.DurationSeconds, plan.DurationSource));
    }

    // #906, ADR 0061 section 3.
    [Fact]
    public void A_typed_duration_is_kept_as_typed_and_dropping_it_leaves_the_watch_to_count()
    {
        var plan = Plan(Superset());
        var now = new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero);

        Assert.False(plan.TypeDuration(3300, now));
        Assert.Null(plan.DurationSeconds);

        Assert.True(SessionRun.Finish(plan, All(plan), Started, now));
        Assert.False(plan.DropTypedDuration(now));
        Assert.False(plan.TypeDuration(0, now));
        Assert.False(plan.TypeDuration(Session.MaxDurationSeconds + 1, now));

        Assert.True(plan.TypeDuration(3300, now));
        Assert.Equal((3300, DurationSource.Typed), (plan.DurationSeconds, plan.DurationSource));
        Assert.Equal(DurationOrigin.Typed, SessionLoad.Counted(plan.DurationSeconds, plan.DurationSource, 3120)!.Origin);

        Assert.True(plan.DropTypedDuration(now));
        Assert.Null(plan.DurationSeconds);
        Assert.Null(plan.DurationSource);
        Assert.Equal(DurationOrigin.Watch, SessionLoad.Counted(plan.DurationSeconds, plan.DurationSource, 3120)!.Origin);
    }
}
