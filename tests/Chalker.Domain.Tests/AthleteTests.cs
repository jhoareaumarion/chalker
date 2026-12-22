namespace Chalker.Domain.Tests;

public class AthleteTests
{
    [Theory]
    [InlineData("Enzo Muzart", "enzo", "Enzo Muzart")]
    [InlineData(null, "enzo", "enzo")]
    [InlineData("  ", "enzo", "enzo")]
    [InlineData(null, null, "the-subject")]
    public void The_display_name_is_the_name_then_the_username(string? name, string? username, string expected) =>
        Assert.Equal(expected, Athlete.ChooseDisplayName(name, username, "the-subject"));

    [Fact]
    public void A_long_display_name_is_cut_to_the_column_length()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", new string('x', 300), DateTimeOffset.UnixEpoch);

        Assert.Equal(Athlete.DisplayNameMaxLength, athlete.DisplayName.Length);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(null)]
    public void A_weekly_target_is_none_or_from_1_to_7(int? target)
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);

        Assert.True(athlete.ChooseWeeklyTarget(target));
        Assert.Equal((short?)target, athlete.WeeklyTarget);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    public void A_weekly_target_outside_1_to_7_is_refused_and_changes_nothing(int target)
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        athlete.ChooseWeeklyTarget(3);

        Assert.False(athlete.ChooseWeeklyTarget(target));
        Assert.Equal((short?)3, athlete.WeeklyTarget);
    }

    [Theory]
    [InlineData("chest")]
    [InlineData("wrist")]
    [InlineData(null)]
    public void The_polar_sensor_is_chest_wrist_or_left_to_the_inference(string? sensor)
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        athlete.ChoosePolarSensor("wrist");

        Assert.True(athlete.ChoosePolarSensor(sensor));
        Assert.Equal(sensor, athlete.PolarSensor);
    }

    [Fact]
    public void Another_polar_sensor_is_refused_and_changes_nothing()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        athlete.ChoosePolarSensor("chest");

        Assert.False(athlete.ChoosePolarSensor("elbow"));
        Assert.Equal("chest", athlete.PolarSensor);
    }

    [Fact]
    public void The_sensor_of_Garmin_is_checked_the_same_way_and_leaves_Polars_alone()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        athlete.ChoosePolarSensor("chest");

        Assert.True(athlete.ChooseGarminSensor("wrist"));
        Assert.False(athlete.ChooseGarminSensor("elbow"));
        Assert.Equal(("wrist", "chest"), (athlete.GarminSensor, athlete.PolarSensor));
        Assert.True(athlete.ChooseGarminSensor(null));
        Assert.Null(athlete.GarminSensor);
    }
}
