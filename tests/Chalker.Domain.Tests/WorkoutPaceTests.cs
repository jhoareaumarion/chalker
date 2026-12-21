namespace Chalker.Domain.Tests;

// #901, ADR 0061 section 3: distance and pace for a cardio sport only, in the unit of its sport.
public class WorkoutPaceTests
{
    [Theory]
    [InlineData("running", 5200, 1680, PaceUnit.PerKilometre, 323.08)]
    [InlineData("walking", 4000, 2880, PaceUnit.PerKilometre, 720)]
    [InlineData("rowing_machine", 2000, 480, PaceUnit.Per500Metres, 120)]
    [InlineData("cycling", 30000, 3600, PaceUnit.KilometresPerHour, 30)]
    [InlineData("pool_swimming", 1500, 1800, PaceUnit.Per100Metres, 120)]
    public void The_pace_is_in_the_unit_of_the_sport(string sport, int meters, int seconds, PaceUnit unit, double value)
    {
        var pace = WorkoutPace.Of(sport, meters, seconds);

        Assert.Equal(unit, pace?.Unit);
        Assert.Equal(value, pace!.Value, 2);
    }

    [Theory]
    [InlineData("strength_training", 5000, 1800)]
    [InlineData("other", 5000, 1800)]
    [InlineData("running", null, 1800)]
    [InlineData("running", 0, 1800)]
    [InlineData("running", 5000, 0)]
    public void Without_a_cardio_sport_a_distance_or_a_duration_there_is_no_pace(string sport, int? meters, int seconds) =>
        Assert.Null(WorkoutPace.Of(sport, meters, seconds));

    [Fact]
    public void Every_cardio_sport_has_a_pace() => Assert.Equal(Workout.CardioSports.Order(), WorkoutPace.Units.Keys.Order());

    [Fact]
    public void The_maximum_heart_rate_is_shown_unless_measured_at_the_wrist()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "running", DateTimeOffset.UnixEpoch, 1680, 159, 183, 5200);
        Assert.True(workout.ShowsMaximum);
        workout.SetHeartRateSource(Workout.Chest);
        Assert.True(workout.ShowsMaximum);
        workout.SetHeartRateSource(Workout.Wrist);
        Assert.False(workout.ShowsMaximum);
    }
}
