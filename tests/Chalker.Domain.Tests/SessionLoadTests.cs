namespace Chalker.Domain.Tests;

// #899, ADR 0061 section 3: the rating times the duration in minutes, a whole number.
public class SessionLoadTests
{
    [Theory]
    [InlineData(7, 3000, 350)]
    [InlineData(7, 3120, 364)]
    [InlineData(10, 60, 10)]
    [InlineData(1, 90, 2)]
    [InlineData(5, 3029, 250)]
    [InlineData(5, 3030, 255)]
    public void The_load_is_the_rating_times_the_minutes(short rating, int seconds, int load) => Assert.Equal(load, SessionLoad.Of(rating, seconds));

    [Theory]
    [InlineData(null, 3000)]
    [InlineData(7, null)]
    [InlineData(7, 0)]
    [InlineData(7, 29)]
    public void Without_a_rating_or_a_duration_there_is_no_load(int? rating, int? seconds) => Assert.Null(SessionLoad.Of((short?)rating, seconds));
}

// #901, ADR 0061 section 3: the duration that counts is a typed one, then the linked workout's, then the run's.
public class CountedDurationTests
{
    [Theory]
    [InlineData(3000, DurationSource.Typed, 3120, 3000, DurationOrigin.Typed)]
    [InlineData(3000, DurationSource.Run, 3120, 3120, DurationOrigin.Watch)]
    [InlineData(null, null, 3120, 3120, DurationOrigin.Watch)]
    [InlineData(3000, DurationSource.Run, null, 3000, DurationOrigin.Run)]
    [InlineData(3000, DurationSource.Run, 0, 3000, DurationOrigin.Run)]
    public void A_typed_duration_wins_then_the_watch_then_the_run(int? session, DurationSource? source, int? watch, int seconds, DurationOrigin origin) =>
        Assert.Equal(new CountedDuration(seconds, origin), SessionLoad.Counted(session, source, watch));

    [Fact]
    public void Without_any_duration_none_counts() => Assert.Null(SessionLoad.Counted(null, null, null));
}
