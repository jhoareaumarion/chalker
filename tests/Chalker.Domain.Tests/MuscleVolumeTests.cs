using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #387: the weekly volume of each muscle over the last 21 days (ADR 0039).
public class MuscleVolumeTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static IReadOnlyDictionary<string, decimal> Score(string muscle, decimal score) => new Dictionary<string, decimal> { [muscle] = score };

    [Theory]
    [InlineData(0, 7)] // the first session is today: one session is not extrapolated
    [InlineData(5, 7)] // 6 days, still under the floor
    [InlineData(6, 7)]
    [InlineData(10, 11)] // the days since the first session, today included
    [InlineData(20, 21)]
    [InlineData(21, 21)] // never more than the window
    [InlineData(400, 21)]
    public void The_history_is_the_days_since_the_first_session_between_7_and_21(int ageOfFirst, int days) =>
        Assert.Equal(days, MuscleVolume.HistoryDays(Today.AddDays(-ageOfFirst), Today));

    [Fact]
    public void The_volume_is_the_sum_of_the_scores_per_week_of_history()
    {
        var sessions = new[] { (Today, Score("quads", 6)), (Today.AddDays(-10), Score("quads", 8)) };

        // 14 of 14 over 2 weeks of history.
        var volume = MuscleVolume.Of(sessions, Today, historyDays: 14);

        Assert.Equal(7, volume["quads"]);
    }

    [Fact]
    public void A_session_out_of_the_window_or_in_the_future_counts_nothing()
    {
        var sessions = new[] { (Today.AddDays(-MuscleVolume.Days), Score("quads", 30)), (Today.AddDays(1), Score("quads", 30)), (Today.AddDays(-MuscleVolume.Days + 1), Score("glutes", 7)) };

        var volume = MuscleVolume.Of(sessions, Today, historyDays: 21);

        Assert.False(volume.ContainsKey("quads"));
        Assert.Equal(7m / 3, volume["glutes"]);
    }

    [Fact]
    public void The_levels_start_at_10_5_and_any_work()
    {
        var volume = new Dictionary<string, decimal> { ["quads"] = 10, ["glutes"] = 9.9m, ["lats"] = 5, ["abs"] = 4.9m, ["pecs"] = 0.04m, ["calves"] = 0 };

        var levels = MuscleVolume.Levels(volume)!;

        Assert.Equal(["quads"], levels.Principal);
        Assert.Equal(["glutes", "lats"], levels.Secondary.OrderBy(m => m, StringComparer.Ordinal));
        Assert.Equal(["abs", "pecs"], levels.Support.OrderBy(m => m, StringComparer.Ordinal));
    }

    [Fact]
    public void Without_any_work_there_are_no_levels() => Assert.Null(MuscleVolume.Levels(new Dictionary<string, decimal>()));
}
