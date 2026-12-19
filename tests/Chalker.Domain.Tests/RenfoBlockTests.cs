namespace Chalker.Domain.Tests;

// #746, ADR 0053: a Renfo made of blocks of rounds, each movement in reps or in time; one block is the Renfo of before.
public class RenfoBlockTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Plank = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly string[] Lifts = ["Back squat", "Pull-up"];
    private static readonly DateTime Started = new(2026, 12, 19, 18, 5, 0);

    // « 12 reps with 22 kg » then « 45 s », then a squat of 15 reps.
    private static PartFields Renfo(string?[]? rounds, params (Guid Movement, int Block)[] lines) => new(PartType.Accessory, null, Times: "1", BlockRounds: rounds,
        Movements: [.. lines.Select(l => l.Movement == Plank
            ? new LineFields(l.Movement, null, [new QuantityFields("s", "45")], Block: l.Block)
            : l.Movement == Row ? new LineFields(l.Movement, "12", [new QuantityFields("kg", "22.5")], Block: l.Block)
            : new LineFields(l.Movement, "15", Block: l.Block))]);

    private static AccessoryPart Saved(PartFields fields, bool planned = false)
    {
        var (value, errors) = SessionInput.Validate(Now, null, [fields], Now, planned);
        Assert.Empty(errors);
        return Assert.IsType<AccessoryPart>(Assert.Single(value!.Parts));
    }

    private static string Said(SessionPart part) => string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => l[0].MovementId == Row ? "row" : l[0].MovementId == Plank ? "plank" : "squat"))}"));

    private static Session Plan(PartFields fields)
    {
        var (input, errors) = SessionInput.Validate(Now, null, [fields], Now, planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, new DateTimeOffset(Now, TimeSpan.Zero));
    }

    [Fact]
    public void Each_block_has_its_rounds_and_a_movement_is_in_reps_or_in_time()
    {
        var part = Saved(Renfo(["3", "2"], (Row, 0), (Plank, 0), (Squat, 1)));

        Assert.Equal("3: row, plank | 2: squat", Said(part));
        Assert.Equal(1, part.Times);
        Assert.Equal([(short)0, 0, 1], part.Lines().Select(l => l[0].Block));
        var plank = part.Lines()[1][0];
        Assert.Null(plank.Reps);
        Assert.Equal((QuantityUnit.Second, 45m), (plank.Quantities.Single().Unit, plank.Quantities.Single().Value));
        Assert.Equal((short?)12, part.Lines()[0][0].Reps);
    }

    // A Renfo has always counted its rounds in Times: one block is saved so, and reads as it did.
    [Theory]
    [InlineData("1", 1)]
    [InlineData("4", 4)]
    [InlineData("10", 10)]
    public void One_block_of_up_to_ten_rounds_is_saved_as_the_number_of_times_without_blocks(string rounds, int times)
    {
        var part = Saved(Renfo([rounds], (Row, 0), (Plank, 0)) with { Times = "7" });

        Assert.Null(part.BlockRounds);
        Assert.Equal(times, part.Times);
        Assert.Equal($"{times}: row, plank", Said(part));
    }

    [Fact]
    public void One_block_of_more_than_ten_rounds_keeps_its_block_because_times_stops_at_ten()
    {
        var part = Saved(Renfo(["11"], (Row, 0), (Plank, 0)));

        Assert.Equal([(short)11], part.BlockRounds!);
        Assert.Equal(1, part.Times);
        Assert.Equal("11: row, plank", Said(part));
    }

    [Fact]
    public void Without_blocks_it_is_the_renfo_of_before_one_block_of_its_times()
    {
        foreach (var none in new string?[]?[] { null, [] })
        {
            var part = Saved(Renfo(none, (Row, 0), (Plank, 0)) with { Times = "3" });

            Assert.Null(part.BlockRounds);
            Assert.Equal("3: row, plank", Said(part));
            Assert.Equal(3, SessionRun.Rounds(part));
            Assert.Equal(3, part.RoundsOf(part.Lines()[0][0]));
        }
    }

    [Fact]
    public void A_block_left_without_a_line_is_dropped_and_a_line_of_no_block_is_in_the_last_one()
    {
        Assert.Equal("3: row | 2: squat", Said(Saved(Renfo(["3", "", "2"], (Squat, 2), (Row, 0)))));
        Assert.Equal("3: row | 2: squat", Said(Saved(Renfo(["3", "2"], (Row, -4), (Squat, 12)))));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("100")]
    public void The_rounds_of_a_block_are_1_to_99(string rounds)
    {
        var (_, errors) = SessionInput.Validate(Now, null, [Renfo(["3", rounds], (Row, 0), (Squat, 1))], Now);

        var error = Assert.Single(errors);
        Assert.Equal((SessionError.BlockRoundsInvalid, 1, 0), (error.Code, error.Block, error.Part));
    }

    [Fact]
    public void The_lines_of_the_blocks_are_counted_together()
    {
        (Guid, int)[] lines = [.. Enumerable.Range(0, 16).Select(i => (Row, i / 8))];

        Assert.Equal(15, Saved(Renfo(["3", "2"], lines[..15])).Lines().Count);
        var (_, errors) = SessionInput.Validate(Now, null, [Renfo(["3", "2"], lines)], Now);
        Assert.Equal(SessionError.MovementCountInvalid, Assert.Single(errors).Code);
    }

    [Fact]
    public void A_renfo_has_no_score_to_give_or_to_refuse()
    {
        var part = Saved(Renfo(["3", "2"], (Row, 0), (Squat, 1)) with { Rounds = "5", TimeMinutes = "3" });

        Assert.False(part.HasScore);
    }

    [Fact]
    public void A_run_goes_through_the_rounds_of_every_block_and_counts_them_on()
    {
        var plan = Plan(Renfo(["3", "2"], (Row, 0), (Plank, 0), (Squat, 1)));

        var steps = SessionRun.Steps(plan);

        Assert.Equal(5, SessionRun.Rounds(plan.Parts[0]));
        Assert.Equal([1, 1, 2, 2, 3, 3, 4, 5], steps.Select(s => s.Round));
        Assert.Equal([RunStepKind.Set, RunStepKind.Timed, RunStepKind.Set, RunStepKind.Timed, RunStepKind.Set, RunStepKind.Timed, RunStepKind.Set, RunStepKind.Set], steps.Select(s => s.Kind));
        Assert.Equal([Row, Plank, Row, Plank, Row, Plank, Squat, Squat], steps.Select(s => s.MovementId!.Value));
        Assert.Equal(45, steps[1].Seconds);
        Assert.Equal([12, null, 12, null, 12, null, 15, 15], steps.Select(s => s.Reps));
    }

    [Fact]
    public void A_renfo_of_before_runs_as_before()
    {
        var plan = Plan(Renfo(null, (Row, 0), (Plank, 0)) with { Times = "3" });

        var steps = SessionRun.Steps(plan);

        Assert.Equal(3, SessionRun.Rounds(plan.Parts[0]));
        Assert.Equal([1, 1, 2, 2, 3, 3], steps.Select(s => s.Round));
        Assert.Equal([RunStepKind.Set, RunStepKind.Timed, RunStepKind.Set, RunStepKind.Timed, RunStepKind.Set, RunStepKind.Timed], steps.Select(s => s.Kind));
    }

    [Fact]
    public void The_sets_as_planned_follow_the_rounds_of_the_blocks()
    {
        var plan = Plan(Renfo(["3", "2"], (Row, 0), (Plank, 0), (Squat, 1)));
        var results = All(plan);

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        Assert.Equal([12, null, 12, null, 12, null, 15, 15], plan.PlannedSets.Select(s => (int?)s.Reps));
    }

    [Fact]
    public void A_plan_done_as_written_keeps_its_blocks()
    {
        var plan = Plan(Renfo(["3", "2"], (Row, 0), (Plank, 0), (Squat, 1)));

        Assert.True(SessionRun.Finish(plan, All(plan), Started, DateTimeOffset.UnixEpoch));

        var part = Assert.Single(plan.Parts);
        Assert.Equal("3: row, plank | 2: squat", Said(part));
        Assert.Equal([(short)3, 2], part.BlockRounds);
        Assert.False(plan.IsPlanned);
    }

    // What is done is kept set by set, one set for each round done, as for a Renfo of before.
    [Fact]
    public void A_plan_done_otherwise_keeps_each_round_done_as_a_set_of_its_line()
    {
        var plan = Plan(Renfo(["3", "2"], (Row, 0), (Plank, 0), (Squat, 1)));
        var results = All(plan);
        results[0] = new RunResult(10, 22.5m);
        results.Remove(7);

        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));

        var part = Assert.Single(plan.Parts);
        Assert.Null(part.BlockRounds);
        Assert.Equal(1, part.Times);
        var lines = part.Lines();
        Assert.Equal([Row, Plank, Squat], lines.Select(l => l[0].MovementId));
        Assert.Equal([10, 12, 12], lines[0].Select(s => (int?)s.Reps));
        Assert.Equal([null, null, null], lines[1].Select(s => (int?)s.Reps));
        Assert.Equal([45m, 45m, 45m], lines[1].Select(s => s.Quantities.Single().Value));
        Assert.Single(lines[2]);
    }

    [Fact]
    public void The_rounds_of_a_block_multiply_the_work_of_its_lines_in_the_muscle_map()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
        var ids = Lifts.ToDictionary(n => n, _ => Guid.NewGuid());
        var seeds = ids.ToDictionary(i => i.Value, i => catalogue.Find(Movement.KeyOf(i.Key))!);
        PartFields Part(string?[]? rounds, string times, params (string Name, int Block)[] lines) => new(PartType.Accessory, null, Times: times, BlockRounds: rounds,
            Movements: [.. lines.Select(l => new LineFields(ids[l.Name], "10", Block: l.Block))]);
        IReadOnlyDictionary<string, decimal> Scores(params PartFields[] parts) => SessionMuscles.Scores(
            parts.Select(p => Saved(p)), id => seeds[id].Muscles, id => seeds[id].IsRest, (_, _, _) => 1);

        var blocks = Scores(Part(["3", "2"], "1", ("Back squat", 0), ("Pull-up", 1)));
        var apart = Scores(Part(null, "3", ("Back squat", 0)), Part(null, "2", ("Pull-up", 0)));
        var once = Scores(Part(null, "1", ("Back squat", 0), ("Pull-up", 0)));

        Assert.Equal(apart.OrderBy(s => s.Key, StringComparer.Ordinal), blocks.OrderBy(s => s.Key, StringComparer.Ordinal));
        Assert.NotEqual(once.Sum(s => s.Value), blocks.Sum(s => s.Value));
    }

    // #746: a movement held for a time with its load keeps both quantities, is run by its seconds with the load, and keeps both
    // when what is done differs from the plan.
    private static PartFields Loaded() => new(PartType.Accessory, null, Times: "1", BlockRounds: ["2"],
        Movements: [new LineFields(Plank, null, [new QuantityFields("kg", "10"), new QuantityFields("s", "45")], Block: 0), new LineFields(Row, "12", [new QuantityFields("kg", "22.5")], Block: 0)]);

    [Fact]
    public void A_line_in_time_keeps_its_load_and_its_time_and_is_run_by_its_seconds_with_the_load()
    {
        var part = Saved(Loaded());
        Assert.Equal([(QuantityUnit.Kg, 10m), (QuantityUnit.Second, 45m)], part.Lines()[0][0].OrderedQuantities().Select(q => (q.Unit, q.Value)));

        var plan = Plan(Loaded());
        var steps = SessionRun.Steps(plan);
        var held = steps.First(step => step.MovementId == Plank);
        Assert.Equal((RunStepKind.Timed, 45, 10m), (held.Kind, held.Seconds, held.LoadKg));
        Assert.True(held.Loadable);

        var results = All(plan);
        results[1] = new RunResult(null, 12.5m);
        Assert.True(SessionRun.Finish(plan, results, Started, DateTimeOffset.UnixEpoch));
        var lines = Assert.Single(plan.Parts).Lines();
        Assert.Equal([(QuantityUnit.Kg, 10m), (QuantityUnit.Second, 45m)], lines[0][0].OrderedQuantities().Select(q => (q.Unit, q.Value)));
        Assert.Equal(2, lines[0].Count);
    }

    private static Dictionary<int, RunResult> All(Session plan) => SessionRun.Steps(plan)
        .Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest)
        .ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg));
}
