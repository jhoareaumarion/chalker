namespace Chalker.Domain.Tests;

// #898, ADR 0061 section 2: a workout as Chalker keeps it, the common model first, the pass-through details apart.
public class WorkoutTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 18, 5, 0, TimeSpan.FromHours(1));

    [Fact]
    public void A_workout_of_the_common_model_ends_after_its_duration_and_has_no_details()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "strength_training", Start, 3120, 148, 184, 0);

        Assert.Equal((Start.ToUniversalTime(), Start.AddMinutes(52).ToUniversalTime(), 3120), (workout.StartsAt, workout.EndsAt, workout.DurationSeconds));
        Assert.Equal(((short?)148, (short?)184, (int?)0), (workout.AverageHeartRate, workout.MaximumHeartRate, workout.DistanceMeters));
        Assert.Null(workout.ZoneSeconds);
        Assert.Null(workout.HeartRate);
        Assert.Null(workout.HeartRateSource);
        Assert.Null(workout.SessionId);
        Assert.Null(workout.DismissedSessionId);
    }

    [Fact]
    public void An_implausible_value_is_left_out()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "running", Start, -5, 0, 400, -1);

        Assert.Equal((0, Start.ToUniversalTime()), (workout.DurationSeconds, workout.EndsAt));
        Assert.Null(workout.AverageHeartRate);
        Assert.Null(workout.MaximumHeartRate);
        Assert.Null(workout.DistanceMeters);
    }

    [Fact]
    public void The_heart_rate_is_the_mean_of_each_five_seconds()
    {
        int?[] samples = [100, 102, 104, 106, 108, 120, 121, null, 300, 123, 130];

        // 100..108; 120, 121, 123 (null and 300 left out); 130.
        Assert.Equal([(short?)104, 121, 130], Workout.EveryStep(samples, 1));
    }

    [Fact]
    public void Samples_slower_than_five_seconds_leave_steps_empty()
    {
        Assert.Equal([(short?)100, null, 110], Workout.EveryStep([100, 110], 10));
        Assert.Equal([(short?)100, 110], Workout.EveryStep([100, 110], 5));
    }

    [Fact]
    public void Without_a_valid_sample_or_a_rate_there_is_no_heart_rate()
    {
        Assert.Null(Workout.EveryStep([], 1));
        Assert.Null(Workout.EveryStep([null, 0], 1));
        Assert.Null(Workout.EveryStep([100], 0));
    }

    [Fact]
    public void The_zones_are_kept_in_order_only_when_all_five_are_given()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "other", Start, 3120, null, null, null);
        workout.SetZones([(2, 111, 130, 600), (1, 93, 111, 480), (3, 130, 148, 900), (5, 167, 185, 492), (4, 148, 167, 650)]);

        Assert.Equal([480, 600, 900, 650, 492], workout.ZoneSeconds!);
        Assert.Equal([(short)93, 111, 130, 148, 167], workout.ZoneLowerLimits!);
        Assert.Equal([(short)111, 130, 148, 167, 185], workout.ZoneUpperLimits!);

        workout.SetZones([(1, 93, 111, 480), (5, 167, 185, 492)]);
        Assert.Null(workout.ZoneSeconds);
        Assert.Null(workout.ZoneLowerLimits);
        Assert.Null(workout.ZoneUpperLimits);
    }

    [Theory]
    [InlineData("chest", "chest")]
    [InlineData("wrist", "wrist")]
    [InlineData("elbow", null)]
    [InlineData(null, null)]
    public void The_source_of_the_heart_rate_is_chest_wrist_or_unknown(string? given, string? kept)
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "other", Start, 3120, null, null, null);
        workout.SetHeartRateSource(given);

        Assert.Equal(kept, workout.HeartRateSource);
    }

    [Theory]
    // The athlete's choice wins over what was inferred, in both directions.
    [InlineData("wrist", true, false, true, "wrist")]
    [InlineData("chest", false, false, false, "chest")]
    // No choice: the inference of the RR intervals, which is certain.
    [InlineData(null, true, false, false, "chest")]
    [InlineData(null, true, false, true, "chest")]
    // No choice, no RR: unknown until #861 confirms that it means the wrist, then the wrist for a workout with its details.
    [InlineData(null, false, true, false, null)]
    [InlineData(null, false, true, true, "wrist")]
    [InlineData(null, false, false, true, null)]
    public void The_source_in_use_is_the_choice_then_the_inference_then_unknown(string? choice, bool rr, bool details, bool noRrMeansWrist, string? expected)
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "other", Start, 3120, null, null, null);
        if (rr)
        {
            workout.SetHeartRateSource(Workout.Chest);
        }

        if (details)
        {
            workout.SetHeartRate([100, 110, 120], 5);
        }

        Assert.Equal(expected, workout.SourceFor(choice, noRrMeansWrist));
    }

    [Fact]
    public void Nothing_tells_the_source_of_a_Garmin_workout_but_the_athletes_choice()
    {
        var workout = Workout.Receive("garmin", "G1", "other", Start, 3120, null, null, null);
        workout.SetZones([.. Enumerable.Range(1, 5).Select(i => (i, (int?)(80 + (i * 15)), (int?)(95 + (i * 15)), (int?)60))]);

        Assert.NotNull(workout.ZoneSeconds);
        Assert.Null(workout.SourceFor(null, noRrMeansWrist: true));
        Assert.Equal(Workout.Wrist, workout.SourceFor(Workout.Wrist, noRrMeansWrist: true));
        Assert.Equal(Workout.Chest, workout.SourceFor(Workout.Chest, noRrMeansWrist: false));
    }

    [Fact]
    public void Linking_takes_one_session_and_unlinking_keeps_it_from_being_proposed_again_to_it()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "strength_training", Start, 3120, 148, 184, null);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        workout.Dismiss(first);

        Assert.True(workout.Link(first));
        Assert.Equal((first, (Guid?)null), (workout.SessionId, workout.DismissedSessionId));
        Assert.False(workout.Link(second));
        workout.Dismiss(second);
        Assert.Equal((first, (Guid?)null), (workout.SessionId, workout.DismissedSessionId));

        Assert.True(workout.Unlink());
        Assert.Equal(((Guid?)null, first), (workout.SessionId, workout.DismissedSessionId));
        Assert.False(workout.Unlink());
    }

    [Theory]
    [InlineData("running", true)]
    [InlineData("rowing_machine", true)]
    [InlineData("indoor_cycling", true)]
    [InlineData("pool_swimming", true)]
    [InlineData("walking", true)]
    [InlineData("strength_training", false)]
    [InlineData("generic", false)]
    [InlineData("other", false)]
    public void Only_a_run_a_row_a_ride_a_swim_or_a_walk_is_cardio(string sport, bool cardio) =>
        Assert.Equal(cardio, Workout.Receive("polar", "Xk3aP0", sport, Start, 1800, null, null, null).IsCardio);
}
