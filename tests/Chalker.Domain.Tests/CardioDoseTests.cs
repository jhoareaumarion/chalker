namespace Chalker.Domain.Tests;

// #901, ADR 0061 section 3: Edwards' TRIMP, the minutes in each zone times its number, on the minutes shown.
public class CardioDoseTests
{
    [Fact]
    public void The_dose_is_the_minutes_in_each_zone_times_its_number()
    {
        // 13, 21, 5, 9 and 4 minutes: 13 + 42 + 15 + 36 + 20.
        Assert.Equal(126, CardioDose.Of([780, 1260, 300, 540, 240]));
    }

    [Fact]
    public void Each_zone_counts_its_whole_minutes_as_shown()
    {
        // 8, 10, 15, 10 min 50 s and 8 min 12 s: 8, 10, 15, 11 and 8 minutes.
        Assert.Equal([8, 10, 15, 11, 8], CardioDose.ZoneMinutes([480, 600, 900, 650, 492])!);
        Assert.Equal(8 + 20 + 45 + 44 + 40, CardioDose.Of([480, 600, 900, 650, 492]));
    }

    [Fact]
    public void Without_the_five_zones_there_is_no_dose()
    {
        Assert.Null(CardioDose.Of(null));
        Assert.Null(CardioDose.Of([600, 600, 600, 600]));
        Assert.Null(CardioDose.Of([600, 600, -1, 600, 600]));
    }

    [Fact]
    public void A_workout_without_zones_has_no_dose_and_one_with_them_has_its_own()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "strength_training", DateTimeOffset.UnixEpoch, 3120, 131, 184, null);
        Assert.Null(workout.CardioDose);

        workout.SetZones([(1, 95, 113, 780), (2, 114, 132, 1260), (3, 133, 151, 300), (4, 152, 170, 540), (5, 171, 190, 240)]);
        Assert.Equal(126, workout.CardioDose);
    }
}
