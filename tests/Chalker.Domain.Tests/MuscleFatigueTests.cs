namespace Chalker.Domain.Tests;

// #374, ADR 0036.
public class MuscleFatigueTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    [Theory]
    [InlineData(0, "principal")]
    [InlineData(1, "secondary")]
    [InlineData(2, "support")]
    [InlineData(3, "support")]
    [InlineData(4, "none")]
    public void A_score_of_five_fades_by_half_every_day_and_a_half(int age, string level)
    {
        Assert.Equal(level, LevelOf(MuscleFatigue.Of([Session(age, 5)], Today)));
    }

    [Fact]
    public void The_sessions_add_up()
    {
        // 3 today, and 6 x 0.63 = 3.8 from yesterday.
        Assert.Equal("principal", LevelOf(MuscleFatigue.Of([Session(0, 3), Session(1, 6)], Today)));
    }

    [Theory]
    [InlineData(6, "support")]
    [InlineData(7, "none")]
    [InlineData(-1, "none")]
    public void Only_the_last_seven_days_count(int age, string level)
    {
        Assert.Equal(level, LevelOf(MuscleFatigue.Of([Session(age, 20)], Today)));
    }

    private static (DateOnly, IReadOnlyDictionary<string, decimal>) Session(int age, decimal quads) =>
        (Today.AddDays(-age), new Dictionary<string, decimal> { ["quads"] = quads });

    private static string LevelOf(MuscleLevels? levels) =>
        levels is null ? "none" : levels.Principal.Count > 0 ? "principal" : levels.Secondary.Count > 0 ? "secondary" : "support";
}
