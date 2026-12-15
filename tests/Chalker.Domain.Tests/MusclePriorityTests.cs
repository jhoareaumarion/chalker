using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #388: which muscles to strengthen first (ADR 0039).
public class MusclePriorityTests
{
    private static readonly IReadOnlyDictionary<string, decimal> None = new Dictionary<string, decimal>();

    [Theory]
    [InlineData(0, 0, 1)] // neither trained nor fatigued
    [InlineData(10, 0, 0)] // trained enough
    [InlineData(25, 0, 0)] // never below nothing
    [InlineData(5, 0, 0.5)]
    [InlineData(0, 5, 0.5)]
    [InlineData(5, 5, 0.25)]
    public void The_priority_falls_with_the_volume_and_the_fatigue(decimal volume, decimal fatigue, double priority) =>
        Assert.Equal(priority, (double)MusclePriority.Of(volume, fatigue * MuscleFatigue.Thresholds.Principal / 10), precision: 6);

    [Fact]
    public void A_muscle_fatigued_to_the_high_level_is_no_priority() =>
        Assert.Equal(0, MusclePriority.Of(0, MuscleFatigue.Thresholds.Principal));

    [Theory]
    [InlineData(4, "high")] // 0.6
    [InlineData(5, "medium")]
    [InlineData(7, "medium")] // 0.3
    [InlineData(7.1, "low")]
    [InlineData(9, "low")] // 0.1
    [InlineData(9.1, null)]
    public void The_levels_start_at_0_6_0_3_and_0_1(decimal volume, string? level)
    {
        var levels = MusclePriority.Levels(new Dictionary<string, decimal> { ["quads"] = volume }, None)!;

        // Every other muscle was not worked: it is the first priority.
        Assert.Equal(12, levels.Principal.Count(m => m != "quads"));
        Assert.Equal(level, levels.Principal.Contains("quads") ? "high" : levels.Secondary.Contains("quads") ? "medium" : levels.Support.Contains("quads") ? "low" : null);
    }

    [Fact]
    public void A_fatigued_muscle_is_less_of_a_priority()
    {
        var levels = MusclePriority.Levels(None, new Dictionary<string, decimal> { ["delts"] = 5 })!;

        Assert.DoesNotContain("delts", levels.Principal);
        Assert.Contains("delts", levels.Secondary);
    }

    [Fact]
    public void When_every_muscle_was_trained_there_is_nothing_to_report()
    {
        var volume = MovementCatalogue.Muscles.ToDictionary(m => m, _ => 10m);

        Assert.Null(MusclePriority.Levels(volume, None));
    }
}
