namespace Chalker.Domain.Tests;

// #744, ADR 0053: a For Time made of blocks, each with its rounds and its movements.
public class ForTimeBlockTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly Guid Deadlift = Guid.NewGuid();
    private static readonly Guid BoxJump = Guid.NewGuid();
    private static readonly Guid Thruster = Guid.NewGuid();

    private static PartFields ForTime(string?[]? rounds, params (Guid Movement, int Block)[] lines) => new(PartType.ForTime, null, CapMinutes: "15", Outcome: ForTimeOutcome.Capped, RepsMissing: "15", BlockRounds: rounds,
        Movements: [.. lines.Select(l => new LineFields(l.Movement, "10", Block: l.Block))]);

    private static (Valid? Value, IReadOnlyList<FormError> Errors) Check(PartFields fields, bool planned = false)
    {
        var (value, errors) = SessionInput.Validate(Now, null, [fields], Now, planned);
        return (value is null ? null : new Valid(Assert.IsType<ForTimePart>(Assert.Single(value.Parts))), errors);
    }

    private sealed record Valid(ForTimePart Part);

    private static ForTimePart Saved(PartFields fields, bool planned = false)
    {
        var (value, errors) = Check(fields, planned);
        Assert.Empty(errors);
        return value!.Part;
    }

    private static string Said(SessionPart part) => string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => l[0].MovementId == Deadlift ? "deadlift" : l[0].MovementId == BoxJump ? "box jump" : "thruster"))}"));

    [Fact]
    public void Each_block_has_its_rounds_and_its_movements()
    {
        var part = Saved(ForTime(["3", "2"], (Deadlift, 0), (BoxJump, 0), (Thruster, 1)));

        Assert.Equal("3: deadlift, box jump | 2: thruster", Said(part));
        Assert.Equal([0, 1, 2], part.Lines().Select(l => (int)l[0].Position));
        Assert.Equal((1, 15, null), ((int)part.Times, part.RepsMissing, part.RepsAtCap));
    }

    [Fact]
    public void Without_blocks_it_is_the_for_time_of_before()
    {
        foreach (var none in new string?[]?[] { null, [] })
        {
            var part = Saved(ForTime(none, (Deadlift, 0), (BoxJump, 0)) with { Times = "3" });

            Assert.Null(part.BlockRounds);
            Assert.Equal(3, part.Times);
            Assert.Equal("1: deadlift, box jump", Said(part));
        }
    }

    [Fact]
    public void One_block_of_one_round_is_saved_without_blocks_and_one_of_several_is_not()
    {
        Assert.Null(Saved(ForTime(["1"], (Deadlift, 0), (BoxJump, 0))).BlockRounds);
        Assert.Equal("3: deadlift", Said(Saved(ForTime(["3"], (Deadlift, 0)))));
        Assert.Equal("1: deadlift | 1: box jump", Said(Saved(ForTime(["1", "1"], (Deadlift, 0), (BoxJump, 1)))));
    }

    [Fact]
    public void A_block_left_without_a_line_is_dropped_whatever_its_rounds()
    {
        Assert.Equal("3: deadlift | 2: thruster", Said(Saved(ForTime(["3", "", "2"], (Thruster, 2), (Deadlift, 0)))));
        Assert.Null(Saved(ForTime(["1", "5"], (Deadlift, 0))).BlockRounds);
    }

    [Fact]
    public void A_line_of_no_block_is_in_the_last_one()
    {
        Assert.Equal("3: deadlift | 2: thruster", Said(Saved(ForTime(["3", "2"], (Deadlift, -4), (Thruster, 12)))));
    }

    [Fact]
    public void The_rounds_of_the_blocks_take_the_place_of_the_number_of_times()
    {
        Assert.Equal(1, Saved(ForTime(["3"], (Deadlift, 0)) with { Times = "4" }).Times);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("100")]
    [InlineData("deux")]
    public void The_rounds_of_a_block_are_1_to_99(string? rounds)
    {
        var error = Assert.Single(Check(ForTime(["3", rounds], (Deadlift, 0), (Thruster, 1))).Errors);

        Assert.Equal((SessionError.BlockRoundsInvalid, 1, 0), (error.Code, error.Block, error.Part));
        Assert.Equal("99: deadlift", Said(Saved(ForTime(["99"], (Deadlift, 0)))));
    }

    [Fact]
    public void The_lines_of_a_part_are_counted_over_its_blocks()
    {
        (Guid, int)[] lines = [.. Enumerable.Range(0, 16).Select(i => (Deadlift, i / 8))];

        Assert.Equal(15, Saved(ForTime(["3", "2"], lines[..15])).Lines().Count);
        Assert.Equal(SessionError.MovementCountInvalid, Assert.Single(Check(ForTime(["3", "2"], lines)).Errors).Code);
    }

    [Fact]
    public void Blocks_are_read_on_a_for_time_only()
    {
        var fields = new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "5", ExtraReps: "0", TotalRound: true, BlockRounds: ["x"], Movements: [new LineFields(Deadlift, "10", Block: 3)]);
        var (value, errors) = SessionInput.Validate(Now, null, [fields], Now);

        Assert.Empty(errors);
        Assert.Null(value!.Parts[0].BlockRounds);
        Assert.Equal(0, value.Parts[0].Movements[0].Block);
    }

    [Fact]
    public void With_blocks_it_is_no_attempt_of_a_benchmark()
    {
        var fran = new Benchmark("fran", "Fran", PartType.ForTime, []);

        Assert.True(fran.Fits(Saved(ForTime(null, (Thruster, 0)))));
        Assert.False(fran.Fits(Saved(ForTime(["3"], (Thruster, 0)))));
    }

    [Fact]
    public void The_score_of_a_run_keeps_the_blocks()
    {
        var plan = Saved(ForTime(["3", "2"], (Deadlift, 0), (BoxJump, 0), (Thruster, 1)) with { Outcome = null, RepsMissing = null }, planned: true);

        var fields = SessionInput.PlannedFields(plan);
        Assert.Equal(["3", "2"], fields.BlockRounds!);
        Assert.Equal([0, 0, 1], fields.Movements!.Select(l => l.Block));
        var (scored, errors) = SessionInput.Score(plan, new PartFields(PartType.ForTime, null, Outcome: ForTimeOutcome.Finished, TimeMinutes: "13", TimeSeconds: "42"));
        Assert.Empty(errors);
        Assert.Equal(822, Assert.IsType<ForTimePart>(scored).TimeSeconds);
    }
}
