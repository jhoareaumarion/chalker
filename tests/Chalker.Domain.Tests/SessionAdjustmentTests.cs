namespace Chalker.Domain.Tests;

// #909, ADR 0061 section 5: the suggestion of the nights applied to a plan before its run.
public class SessionAdjustmentTests
{
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly Guid KettlebellRow = Guid.NewGuid();
    private static readonly Guid Curl = Guid.NewGuid();
    private static readonly Guid WallBall = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();

    private static StandardKind? StandardOf(PartMovement line) =>
        line.MovementId == KettlebellRow ? StandardKind.Kettlebell : line.MovementId == Curl ? StandardKind.Dumbbell : null;

    private static PartFields Force() => new(PartType.Strength, null, CapMinutes: "15", Lifts: [Squat],
        Sets: [new("5", "60", Warmup: true), new("3", "100"), new("3", "100")]);

    private static PartFields Renfo() => new(PartType.Accessory, null, Times: "3", Movements:
    [
        new LineFields(KettlebellRow, "10", [new QuantityFields("kg", "24")]),
        new LineFields(Curl, "12", [new QuantityFields("kg", "20", Pair: true)]),
    ]);

    private static PartFields ForTime(string times = "5") => new(PartType.ForTime, null, CapMinutes: "15", Times: times, Movements:
    [
        new LineFields(WallBall, "10", [new QuantityFields("kg", "9")]),
        new LineFields(Burpee, "10"),
    ]);

    [Fact]
    public void Lightening_takes_25_percent_off_the_loads_and_the_volume_of_the_wods()
    {
        var plan = SessionRunTests.Plan(Force(), Renfo(), ForTime());

        var changes = SessionAdjustment.Lighten(plan, wodOnly: false, StandardOf);

        var parts = plan.Parts.OrderBy(p => p.Position).ToList();
        Assert.Equal([45m, 75m, 75m], ((StrengthPart)parts[0]).Sets.OrderBy(s => s.Position).Select(s => s.LoadKg));
        // A kettlebell goes to the standard closest to 18 kg (a tie goes up); a dumbbell to the one closest to 15 kg.
        Assert.Equal([20m, 15m], parts[1].Lines().Select(line => line[0].Quantities.Single(q => q.Unit == QuantityUnit.Kg).Value));
        Assert.Equal(3, parts[1].Times);
        var forTime = (ForTimePart)parts[2];
        Assert.Equal((3, 660), (forTime.Blocks()[0].Rounds, forTime.TimeCapSeconds!.Value));
        // The loads of a WOD stay: its volume goes down.
        Assert.Equal(9m, forTime.Lines()[0][0].Quantities.Single().Value);
        Assert.Contains(new AdjustedValue(parts[0], Squat, AdjustedWhat.Load, 100, 75), changes);
        Assert.Contains(new AdjustedValue(parts[2], null, AdjustedWhat.Rounds, 5, 3), changes);
        Assert.Single(changes, c => c.What == AdjustedWhat.Load && c.MovementId == Squat && c.From == 100);
    }

    [Fact]
    public void A_short_night_alone_lightens_the_wod_only()
    {
        var plan = SessionRunTests.Plan(Force(), Renfo(), ForTime());

        var changes = SessionAdjustment.Lighten(plan, wodOnly: true, StandardOf);

        Assert.All(changes, c => Assert.IsType<ForTimePart>(c.Part));
        Assert.Equal(100m, plan.Parts.OfType<StrengthPart>().Single().Sets.Max(s => s.LoadKg));
    }

    [Fact]
    public void A_wod_of_one_round_has_fewer_reps_never_under_1()
    {
        var plan = SessionRunTests.Plan(ForTime("1") with { Movements = [new LineFields(WallBall, "21"), new LineFields(Burpee, "1")] });

        SessionAdjustment.Lighten(plan, wodOnly: true, StandardOf);

        Assert.Equal([15, 1], plan.Parts.Single().Lines().Select(line => (int)line[0].Reps!.Value));
    }

    [Fact]
    public void Timed_wods_go_down_to_the_whole_minute()
    {
        var plan = SessionRunTests.Plan(
            new PartFields(PartType.Amrap, null, DurationMinutes: "14", Movements: [new LineFields(Burpee, "10")]),
            new PartFields(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", Movements: [new LineFields(Burpee, "5")]));

        SessionAdjustment.Lighten(plan, wodOnly: true, StandardOf);

        Assert.Equal(600, plan.Parts.OfType<AmrapPart>().Single().DurationSeconds);
        Assert.Equal(7, plan.Parts.OfType<EmomPart>().Single().IntervalCount);
    }

    [Fact]
    public void A_warm_up_is_kept()
    {
        var plan = SessionRunTests.Plan(Renfo() with { Warmup = true }, ForTime());

        var changes = SessionAdjustment.Lighten(plan, wodOnly: false, StandardOf);

        Assert.DoesNotContain(changes, c => c.Part.IsWarmup);
    }

    [Fact]
    public void A_benchmark_lightened_is_no_longer_its_attempt()
    {
        var plan = SessionRunTests.Plan(ForTime("1"));
        var part = plan.Parts.Single();
        part.MarkAttempt(new Benchmark("test", "Test", PartType.ForTime, []), BenchmarkLevel.Rx);

        SessionAdjustment.Lighten(plan, wodOnly: true, StandardOf);

        Assert.Null(part.BenchmarkKey);
    }

    [Fact]
    public void An_active_recovery_replaces_the_parts_and_the_run_follows_it()
    {
        var plan = SessionRunTests.Plan(Force(), ForTime());
        var version = plan.UpdatedAt;

        SessionAdjustment.Recover(plan, "Récup active · 20 min");

        var part = Assert.IsType<FreeFormPart>(Assert.Single(plan.Parts));
        Assert.Equal("Récup active · 20 min", part.Description);
        Assert.Equal(version, plan.UpdatedAt);
        Assert.Equal([RunStepKind.Free], SessionRun.Steps(plan).Select(s => s.Kind));
    }

    [Fact]
    public void The_run_of_a_lightened_plan_is_saved_as_if_written_so()
    {
        var plan = SessionRunTests.Plan(Force());
        SessionAdjustment.Lighten(plan, wodOnly: false, StandardOf);
        var results = SessionRun.Steps(plan).Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest)
            .ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg));

        Assert.True(SessionRun.Finish(plan, results, new DateTime(2026, 12, 5, 18, 0, 0), DateTimeOffset.UnixEpoch));

        Assert.False(plan.IsPlanned);
        Assert.Equal(75m, plan.Parts.OfType<StrengthPart>().Single().Sets.Max(s => s.LoadKg));
    }

    [Theory]
    [InlineData(100, 75)]
    [InlineData(62.5, 45)]
    [InlineData(20, 15)]
    [InlineData(3, 2.5)]
    [InlineData(2.5, 2.5)]
    public void Barbell_loads_go_down_to_2_5_kg(decimal load, decimal lightened)
    {
        Assert.Equal(lightened, SessionAdjustment.Plates(load));
    }

    [Theory]
    [InlineData(24, 20)]
    [InlineData(32, 24)]
    [InlineData(8, 4)]
    [InlineData(4, 4)]
    public void Kettlebells_go_to_the_standard_just_below(decimal load, decimal lightened)
    {
        Assert.Equal(lightened, SessionAdjustment.Standard(load, Standards.KettlebellKg));
    }

    [Theory]
    [InlineData(12.5, 10)]
    [InlineData(10, 10)]
    [InlineData(22.5, 17.5)]
    public void Dumbbells_go_to_the_standard_just_below(decimal load, decimal lightened)
    {
        Assert.Equal(lightened, SessionAdjustment.Standard(load, Standards.DumbbellKg));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(4, 3)]
    [InlineData(2, 1)]
    [InlineData(1, 1)]
    public void Counts_go_to_the_whole_number_below_never_under_1(int count, int fewer)
    {
        Assert.Equal(fewer, SessionAdjustment.Fewer(count));
    }

    [Theory]
    [InlineData(840, 600)]
    [InlineData(300, 180)]
    [InlineData(90, 60)]
    [InlineData(45, 45)]
    public void Durations_go_to_the_whole_minute_below(int seconds, int shorter)
    {
        Assert.Equal(shorter, SessionAdjustment.Minutes(seconds));
    }
}
