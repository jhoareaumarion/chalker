namespace Chalker.Domain.Tests;

// #747, ADR 0053: a rest between two parts is a duration and nothing else.
public class RestPartTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly DateTime Started = new(2026, 12, 19, 18, 5, 0);
    private static readonly Guid Row = Guid.NewGuid();

    private static PartFields Rest(string? duration) => new(PartType.Rest, null, Rest: duration);

    private static PartFields Renfo(string reps = "12") => new(PartType.Accessory, null, Times: "1", Movements: [new LineFields(Row, reps)]);

    private static IReadOnlyList<(int?, SessionError)> Errors(params PartFields[] parts) => [.. SessionInput.Validate(Now, null, parts, Now).Errors.Select(e => (e.Part, e.Code))];

    private static Session Plan(params PartFields[] parts)
    {
        var (input, errors) = SessionInput.Validate(Now, null, parts, Now, planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, new DateTimeOffset(Now, TimeSpan.Zero));
    }

    private static string Said(IEnumerable<SessionPart> parts) => string.Join(", ", parts.OrderBy(p => p.Position).Select(p => p is RestPart rest ? $"rest {rest.RestSeconds}" : $"renfo {p.Movements.Sum(m => m.Reps)}"));

    [Theory]
    [InlineData("0:05", 5)]
    [InlineData("2:00", 120)]
    [InlineData(" 2 ", 120)]
    [InlineData("30:00", 1800)]
    public void A_rest_is_its_duration(string typed, int seconds)
    {
        var (value, errors) = SessionInput.Validate(Now, null, [Renfo(), Rest(typed)], Now);

        Assert.Empty(errors);
        Assert.Equal(seconds, Assert.IsType<RestPart>(value!.Parts[1]).RestSeconds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0:04")]
    [InlineData("30:01")]
    [InlineData("1:60")]
    [InlineData("x")]
    public void A_rest_without_a_duration_of_0_05_to_30_00_is_refused(string? typed) =>
        Assert.Equal([(1, SessionError.PartRestInvalid)], Errors(Renfo(), Rest(typed)));

    // What another type left in the form counts for nothing.
    [Fact]
    public void A_rest_has_no_text_movement_count_or_warm_up_mark()
    {
        var (value, errors) = SessionInput.Validate(Now, null, [Renfo(), Rest("1:00") with { Description = "Run", Times = "99", Warmup = true, Rounds = "x", Movements = [new LineFields(Row, "0")] }], Now);

        Assert.Empty(errors);
        var rest = value!.Parts[1];
        Assert.Equal((null, (short)1, false, 0, false), (rest.Description, rest.Times, rest.IsWarmup, rest.Movements.Count, rest.HasScore));
    }

    [Fact]
    public void A_session_of_rests_only_is_refused_and_a_rest_is_one_of_the_ten_parts()
    {
        Assert.Equal([(null, SessionError.OnlyRests)], Errors(Rest("1:00")));
        Assert.Equal([(null, SessionError.OnlyRests)], Errors(Rest("1:00"), Rest("2:00")));
        Assert.Empty(Errors([.. Enumerable.Repeat(Rest("1:00"), 9), Renfo()]));
        Assert.Equal([(null, SessionError.PartCountInvalid)], Errors([.. Enumerable.Repeat(Rest("1:00"), 10), Renfo()]));
    }

    [Fact]
    public void A_rest_gives_no_muscle_anything()
    {
        Func<Guid, MuscleLevels?> levels = _ => new MuscleLevels(["back"], [], []);
        IReadOnlyDictionary<string, decimal> Scores(params PartFields[] parts) => SessionMuscles.Scores(Plan(parts).Parts, levels, _ => false, (_, _, _) => 1);

        Assert.Equal(Scores(Renfo()), Scores(Renfo(), Rest("30:00")));
    }

    [Fact]
    public void In_a_run_it_takes_the_place_of_the_rest_between_the_two_parts_around_it()
    {
        var plan = Plan(Renfo(), Rest("3:30"), Renfo(), Renfo(), Rest("0:30"), Rest("1:00"), Renfo());

        var paced = SessionRun.Paced(plan, 90);

        Assert.Equal([210, 90, 90], paced.Where(s => s.BetweenParts).Select(s => s.Seconds!.Value));
        Assert.Equal([RunStepKind.Set, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Rest, RunStepKind.Set], paced.Select(s => s.Kind));
        Assert.DoesNotContain(paced, s => s.Part is RestPart);
        // The server counts the steps to say done only.
        Assert.Equal(4, SessionRun.Steps(plan).Count);
    }

    // Nothing to rest from before the first part, nor for after the last.
    [Fact]
    public void A_rest_that_opens_or_closes_the_session_is_not_run()
    {
        var paced = SessionRun.Paced(Plan(Rest("1:00"), Renfo(), Rest("1:00")));

        Assert.Equal(RunStepKind.Set, Assert.Single(paced).Kind);
    }

    [Fact]
    public void Done_as_planned_the_session_keeps_its_rests()
    {
        var plan = Plan(Renfo(), Rest("2:00"), Renfo());

        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(12, null), [1] = new(12, null) }, Started, DateTimeOffset.UnixEpoch));

        Assert.False(plan.IsPlanned);
        Assert.Equal("renfo 12, rest 120, renfo 12", Said(plan.Parts));
    }

    [Theory]
    [InlineData("0,1", "renfo 10, rest 120, renfo 12")]
    [InlineData("0,2", "renfo 10, rest 120, renfo 12")]
    [InlineData("1,2", "renfo 10, rest 60, renfo 12")]
    [InlineData("1", "renfo 10")]
    public void Done_otherwise_a_rest_stays_between_two_parts_kept(string done, string expected)
    {
        var plan = Plan(Renfo(), Rest("2:00"), Renfo(), Rest("1:00"), Renfo());
        var steps = done.Split(',').Select(int.Parse).ToList();

        Assert.True(SessionRun.Finish(plan, steps.ToDictionary(i => i, i => new RunResult(i == steps[0] ? 10 : 12, null)), Started, DateTimeOffset.UnixEpoch));

        Assert.Equal(expected, Said(plan.Parts));
    }

    [Fact]
    public void A_run_with_nothing_done_saves_nothing_even_with_a_rest() =>
        Assert.False(SessionRun.Finish(Plan(Renfo(), Rest("2:00"), Renfo()), new Dictionary<int, RunResult>(), Started, DateTimeOffset.UnixEpoch));
}
