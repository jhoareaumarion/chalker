namespace Chalker.Domain.Tests;

// #743, ADR 0053: an EMOM whose movements are done in turn, each for its duration.
public class EmomTurnTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();

    private static PartFields Emom(string? total, params string?[] durations) => new(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "12", TotalReps: total,
        Movements: [.. durations.Select((duration, i) => new LineFields(i % 2 == 0 ? Row : Burpee, Interval: duration))]);

    private static EmomPart Valid(PartFields fields, bool planned = false)
    {
        var (value, errors) = SessionInput.Validate(Now, null, [fields], Now, planned);
        Assert.Empty(errors);
        return Assert.IsType<EmomPart>(Assert.Single(value!.Parts));
    }

    private static (SessionError, int?)[] Refused(PartFields fields) => [.. SessionInput.Validate(Now, null, [fields], Now).Errors.Select(e => (e.Code, e.Line))];

    [Fact]
    public void Each_movement_keeps_its_duration_and_the_total_and_the_score_are_one_number()
    {
        var part = Valid(Emom("130", "1:00", "0:20", "0:40"));

        Assert.Equal([60, 20, 40], part.Lines().Select(l => (int?)l[0].IntervalSeconds));
        Assert.Equal((720, 130), (part.TotalSeconds, part.TotalReps));
        Assert.True(part.InTurn);
        Assert.True(part.ShowsIntervals);
        Assert.False(Valid(Emom("130", "1:00", "1")).ShowsIntervals);
    }

    [Fact]
    public void Without_a_duration_it_is_the_emom_of_before()
    {
        var part = Valid(Emom("130", null, ""));

        Assert.All(part.Movements, m => Assert.Null(m.IntervalSeconds));
        Assert.False(part.InTurn);
        Assert.False(part.ShowsIntervals);
    }

    [Theory]
    [InlineData("0:30", "0:30")]
    [InlineData("0:20", "0:40", "2:00")]
    [InlineData("1:30", "0:30")]
    [InlineData("0:20", "0:20", "0:20")]
    // A line added in the session form has none: it lasts a minute.
    [InlineData("0:30", "0:30", null)]
    // A turn as long as the EMOM, and one the total cuts short.
    [InlineData("10:00", "2:00")]
    [InlineData("5:00")]
    public void Movements_that_share_a_minute_fill_it(params string?[] durations) => Valid(Emom("130", durations));

    [Theory]
    [InlineData("0:20", "0:30")]
    [InlineData("0:30", "1:00", "0:30")]
    [InlineData("0:40", "0:40", "0:40")]
    [InlineData("0:30")]
    public void Movements_that_do_not_fill_their_minute_are_refused(params string[] durations) =>
        Assert.Equal([(SessionError.MinuteNotFilled, (int?)null)], Refused(Emom("130", durations)));

    [Theory]
    [InlineData("0:09")]
    [InlineData("10:01")]
    [InlineData("x")]
    public void A_duration_out_of_bounds_is_refused_on_its_line(string duration) =>
        Assert.Equal([(SessionError.MovementIntervalInvalid, (int?)1)], Refused(Emom("130", "1:00", duration)));

    [Fact]
    public void One_turn_holds_in_the_total() =>
        Assert.Equal([(SessionError.TurnOverTotal, (int?)null)], Refused(Emom("130", "10:00", "3:00")));

    [Fact]
    public void The_score_is_asked_as_nothing_gives_it() =>
        Assert.Equal([SessionError.ResultRequired], Refused(Emom("", "1:00")).Select(e => e.Item1));

    [Fact]
    public void Another_type_ignores_the_durations()
    {
        var (value, errors) = SessionInput.Validate(Now, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "5", FullRound: true, Movements: [new(Burpee, "10", Interval: "0:20")])], Now);

        Assert.Empty(errors);
        Assert.Null(Assert.Single(Assert.Single(value!.Parts).Movements).IntervalSeconds);
    }

    [Fact]
    public void It_is_no_attempt_of_a_benchmark_and_an_emom_of_before_still_is()
    {
        var benchmark = new Benchmark("x", "X", PartType.Emom, []);

        Assert.False(benchmark.Fits(Valid(Emom("130", "1:00"))));
        Assert.True(benchmark.Fits(Valid(Emom("130", (string?)null))));
    }
}
