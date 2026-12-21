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
