namespace Chalker.Domain.Tests;

// #791, ADR 0054: an older format that has an equivalent today is saved as it.
public class OlderFormatsTests
{
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Press = Guid.NewGuid();
    private static readonly Guid Rest = Guid.NewGuid();

    private static readonly PartFields Words = new(PartType.FreeForm, "Mobilité");

    private static LineFields Sets(Guid movement, int count) => new(movement, "12", MoreSets: [.. Enumerable.Repeat(new LineSetFields("12"), count - 1)]);

    private static LineFields Pause(string time, params string[] more) => new(Rest, time, IsRest: true, MoreSets: [.. more.Select(t => new LineSetFields(t))]);

    private static PartFields Renfo(params LineFields[] lines) => new(PartType.Accessory, null, Movements: lines);

    private static PartFields ForTime(string? times, params LineFields[] lines) =>
        new(PartType.ForTime, null, Times: times, Outcome: ForTimeOutcome.Finished, TimeMinutes: "8", TimeSeconds: "20", Movements: lines);

    private static IReadOnlyList<SessionPart> Saved(params PartFields[] parts)
    {
        var now = new DateTime(2026, 12, 5, 18, 30, 0);
        var (input, errors) = SessionInput.Validate(now, null, parts, now);
        Assert.Empty(errors);
        return input!.Parts;
    }

    private static string Said(SessionPart part) => string.Join(" ", part.Lines().Select(line => string.Join(",", line.Select(s => s.RestSeconds is { } rest ? $"r{rest}" : $"{s.Reps}"))));

    [Theory]
    [InlineData("3", 3)]
    [InlineData("10", 10)]
    [InlineData("1", null)]
    [InlineData(null, null)]
    public void A_for_time_done_several_times_is_in_rounds(string? times, int? rounds)
    {
        var part = Saved(ForTime(times, new(Row, "21"), new(Press, "15", Block: 2)))[0];

        Assert.Equal(rounds is { } n ? [(short)n] : null, part.BlockRounds);
        Assert.Equal(1, part.Times);
        Assert.Equal([0, 0], part.Lines().Select(l => (int)l[0].Block));
    }

    [Fact]
    public void So_is_one_of_words_only()
    {
        foreach (var part in new[] { ForTime("3") with { Description = "400 m" }, ForTime(null) with { Description = "400 m", BlockRounds = ["3"] } })
        {
            Assert.Equal([(short)3], Saved(part)[0].BlockRounds!);
        }
    }

    [Fact]
    public void An_invalid_count_is_still_refused()
    {
        var now = new DateTime(2026, 12, 5, 18, 30, 0);

        Assert.Equal([new FormError(0, SessionError.TimesInvalid)], SessionInput.Validate(now, null, [ForTime("11", new LineFields(Row, "21"))], now).Errors);
    }

    [Fact]
    public void An_emom_and_an_amrap_keep_their_count()
    {
        var parts = Saved(
            new PartFields(PartType.Emom, null, Times: "2", IntervalSeconds: "120", IntervalCount: "5", Movements: [new(Row, "10")]),
            new PartFields(PartType.Amrap, null, Times: "2", DurationMinutes: "10", Rounds: "5", ExtraReps: "0", Movements: [new(Row, "10")]));

        Assert.All(parts, p => Assert.Equal((2, null), ((int)p.Times, p.BlockRounds)));
    }

    [Fact]
    public void A_rest_said_once_is_said_for_each_set()
    {
        Assert.Equal("12,12,12,12 r90,r90,r90,r90 12,12 r60,r60,r60,r60", Said(Saved(Renfo(Sets(Row, 4), Pause("1:30"), Sets(Press, 2), Pause("1:00")))[0]));
        Assert.Equal("12,12 r90,r90", Said(Saved(Renfo(Sets(Row, 2), Pause("1:30")) with { BlockRounds = ["1"] })[0]));
    }

    [Fact]
    public void A_rest_with_its_own_durations_or_in_a_renfo_in_rounds_is_left()
    {
        Assert.Equal("12,12,12 r60,r90", Said(Saved(Renfo(Sets(Row, 3), Pause("1:00", "1:30")))[0]));
        Assert.Equal("12 r60", Said(Saved(Renfo(Sets(Row, 1), Pause("1:00")))[0]));
        Assert.Equal("12,12,12 r60", Said(Saved(Renfo(Sets(Row, 3), Pause("1:00")) with { Times = "2" })[0]));
        Assert.Equal("12,12,12 r60", Said(Saved(Renfo(Sets(Row, 3), Pause("1:00") with { Block = 1 }) with { BlockRounds = ["2", "1"] })[0]));
    }

    [Fact]
    public void A_renfo_that_is_only_a_rest_is_one_between_two_parts()
    {
        var parts = Saved(Words, Renfo(Pause("4:00")), Words);

        Assert.Equal(240, Assert.IsType<RestPart>(parts[1]).RestSeconds);
    }

    [Fact]
    public void One_with_a_word_to_lose_or_marked_as_a_warm_up_is_left()
    {
        Assert.Equal("Pause café", Assert.IsType<AccessoryPart>(Saved(Words, Renfo(Pause("4:00")) with { Description = "Pause café" })[1]).Description);
        Assert.IsType<AccessoryPart>(Saved(Words, Renfo(Pause("4:00")) with { Description = "x", Warmup = true })[1]);
    }

    [Fact]
    public void A_session_of_rests_alone_is_refused_as_before()
    {
        var now = new DateTime(2026, 12, 5, 18, 30, 0);

        Assert.Equal([new FormError(0, SessionError.DescriptionOrMovementsRequired)], SessionInput.Validate(now, null, [Renfo(Pause("4:00"))], now).Errors);
    }

    [Fact]
    public void A_run_takes_the_rest_after_each_set()
    {
        var plan = SessionRunTests.Plan(Renfo(Sets(Row, 3), Pause("1:30"), Sets(Press, 2)));

        Assert.Equal(
            [(Row, null), (null, 90), (Row, null), (null, 90), (Row, null), (null, 90), (Press, null), (Press, (int?)null)],
            SessionRun.Steps(plan).Select(s => (s.MovementId, s.Seconds)));
    }

    [Fact]
    public void Rounds_partly_done_become_sets_with_a_rest_each()
    {
        // Rounds of one movement, then a block of another: no superset, whose rounds would stay (#824).
        var plan = SessionRunTests.Plan(Renfo(new LineFields(Row, "12"), Pause("1:30"), new LineFields(Press, "12", Block: 1)) with { BlockRounds = ["3", "3"] });
        var steps = SessionRun.Steps(plan);
        // The last set is not done.
        var results = Enumerable.Range(0, steps.Count - 1).Where(i => steps[i].Kind == RunStepKind.Set).ToDictionary(i => i, i => new RunResult(12, null));

        Assert.True(SessionRun.Finish(plan, results, new DateTime(2026, 12, 5, 18, 5, 0), DateTimeOffset.UnixEpoch));
        Assert.Equal("12,12,12 r90,r90,r90 12,12", Said(Assert.Single(plan.Parts)));
    }
}
