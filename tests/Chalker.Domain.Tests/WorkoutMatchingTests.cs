namespace Chalker.Domain.Tests;

// #898, ADR 0061 section 4: a workout is proposed to the done session it overlaps; the athlete confirms.
public class WorkoutMatchingTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly DateOnly Day = new(2026, 12, 15);

    /// <summary>A done session on <see cref="Day"/> at that wall-clock time in Paris (UTC+1 in December).</summary>
    private static MatchedSession Done(int hour, int minute = 0, int? minutes = null, DateOnly? on = null) =>
        new(Guid.NewGuid(), on ?? Day, new TimeOnly(hour, minute), minutes * 60, IsPlanned: false);

    /// <summary>A workout starting at that wall-clock time in Paris on <see cref="Day"/>.</summary>
    private static MatchedWorkout Watch(int hour, int minute, int minutes, Guid? linked = null, Guid? dismissed = null)
    {
        var start = new DateTimeOffset(Day.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.FromHours(1));
        return new(Guid.NewGuid(), start, start.AddMinutes(minutes), linked, dismissed);
    }

    private static IReadOnlyDictionary<Guid, Guid> Match(IEnumerable<MatchedSession> sessions, params MatchedWorkout[] workouts) =>
        WorkoutMatching.Proposals(sessions, workouts, Paris);

    [Fact]
    public void A_workout_within_the_session_is_proposed_to_it()
    {
        var session = Done(18, 0, minutes: 60);
        var workout = Watch(18, 5, 52);

        Assert.Equal(new Dictionary<Guid, Guid> { [session.Id] = workout.Id }, Match([session], workout));
    }

    [Fact]
    public void The_session_is_read_in_the_athletes_zone()
    {
        var session = Done(18, 0, minutes: 60);
        // 18:05 in UTC is 19:05 in Paris: within the hour and its margin.
        var utc = new DateTimeOffset(Day.ToDateTime(new TimeOnly(18, 5)), TimeSpan.Zero);
        var late = new MatchedWorkout(Guid.NewGuid(), utc, utc.AddMinutes(20), null, null);
        Assert.Single(Match([session], late));

        // In New York the session is at 23:00 UTC: the same workout is too early.
        Assert.Empty(WorkoutMatching.Proposals([session], [late], TimeZoneInfo.FindSystemTimeZoneById("America/New_York")));
    }

    [Theory]
    // The session runs 18:00 to 19:00, widened to 17:30 to 19:30.
    [InlineData(17, 0, 31, true)]
    [InlineData(17, 0, 30, false)]
    [InlineData(19, 29, 10, true)]
    [InlineData(19, 30, 10, false)]
    public void The_session_is_widened_by_30_minutes_on_each_side(int hour, int minute, int minutes, bool proposed)
    {
        var session = Done(18, 0, minutes: 60);

        Assert.Equal(proposed, Match([session], Watch(hour, minute, minutes)).Count == 1);
    }

    [Theory]
    // Without a duration, 2 hours: 18:00 to 20:00, widened to 20:30.
    [InlineData(20, 29, true)]
    [InlineData(20, 30, false)]
    public void A_session_without_a_duration_lasts_two_hours(int hour, int minute, bool proposed)
    {
        var session = Done(18, 0);

        Assert.Equal(proposed, Match([session], Watch(hour, minute, 30)).Count == 1);
    }

    [Fact]
    public void With_two_sessions_on_a_day_the_workout_goes_to_the_closest_start_only()
    {
        var morning = Done(10, 0, minutes: 180);
        var noon = Done(12, 30, minutes: 60);
        // Overlaps both: 2 h 50 from the morning's start, 20 min from noon's.
        var workout = Watch(12, 50, 30);

        Assert.Equal(new Dictionary<Guid, Guid> { [noon.Id] = workout.Id }, Match([morning, noon], workout));
    }

    [Fact]
    public void A_session_gets_the_closest_of_two_workouts_and_the_other_none()
    {
        var session = Done(18, 0, minutes: 60);
        var warmup = Watch(17, 40, 15);
        var wod = Watch(18, 5, 40);

        Assert.Equal(new Dictionary<Guid, Guid> { [session.Id] = wod.Id }, Match([session], warmup, wod));
    }

    [Fact]
    public void Each_workout_goes_to_its_own_session_on_a_day_with_two()
    {
        var morning = Done(7, 0, minutes: 60);
        var evening = Done(18, 0, minutes: 60);
        var early = Watch(7, 5, 50);
        var late = Watch(18, 10, 45);

        Assert.Equal(new Dictionary<Guid, Guid> { [morning.Id] = early.Id, [evening.Id] = late.Id }, Match([evening, morning], late, early));
    }

    [Fact]
    public void A_plan_and_a_session_at_midnight_get_no_proposal()
    {
        var plan = Done(18, 0) with { IsPlanned = true };
        var midnight = Done(0, 0, on: Day.AddDays(1));

        Assert.Empty(Match([plan], Watch(18, 5, 50)));
        // Saved before ADR 0018: its time is unknown, not midnight.
        var night = new DateTimeOffset(Day.AddDays(1).ToDateTime(new TimeOnly(0, 10)), TimeSpan.FromHours(1));
        Assert.Empty(Match([midnight], new MatchedWorkout(Guid.NewGuid(), night, night.AddMinutes(30), null, null)));
    }

    [Fact]
    public void A_dismissed_proposal_is_not_made_again_to_that_session()
    {
        var session = Done(18, 0, minutes: 60);

        Assert.Empty(Match([session], Watch(18, 5, 50, dismissed: session.Id)));
        // Dismissed for another session: still proposed to this one.
        Assert.Single(Match([session], Watch(18, 5, 50, dismissed: Guid.NewGuid())));
    }

    [Fact]
    public void A_dismissed_workout_may_go_to_the_other_session_it_overlaps()
    {
        var morning = Done(10, 0, minutes: 180);
        var noon = Done(12, 30, minutes: 60);
        var workout = Watch(12, 50, 30, dismissed: noon.Id);

        Assert.Equal(new Dictionary<Guid, Guid> { [morning.Id] = workout.Id }, Match([morning, noon], workout));
    }

    [Fact]
    public void A_linked_session_and_a_linked_workout_get_no_other_proposal()
    {
        var session = Done(18, 0, minutes: 60);
        var other = Done(18, 30, minutes: 60);
        var linked = Watch(18, 5, 50, linked: session.Id);
        var free = Watch(18, 10, 50);

        // The linked workout is not proposed to the other session; the free one goes to it, not to the linked session.
        Assert.Equal(new Dictionary<Guid, Guid> { [other.Id] = free.Id }, Match([session, other], linked, free));
        Assert.Empty(Match([session], linked, free));
    }

    [Fact]
    public void A_workout_on_another_day_is_not_proposed()
    {
        var session = Done(18, 0, minutes: 60, on: Day.AddDays(-1));

        Assert.Empty(Match([session], Watch(18, 5, 50)));
    }

    // #983, ADR 0062 section 5: two watches recorded the same session.
    [Fact]
    public void Of_two_watches_within_the_same_minute_the_one_with_its_zones_is_proposed()
    {
        var session = Done(18, 0, minutes: 60);
        var polar = Watch(18, 5, 52);
        var garmin = Watch(18, 5, 52) with { Provider = "garmin", HasZones = true };
        garmin = garmin with { StartsAt = garmin.StartsAt.AddSeconds(40) };

        Assert.Equal(garmin.Id, Match([session], polar, garmin)[session.Id]);
        // A minute closer wins over the zones.
        Assert.Equal(polar.Id, Match([session], polar with { StartsAt = polar.StartsAt.AddMinutes(-1) }, garmin)[session.Id]);
    }

    [Fact]
    public void Once_a_watch_is_linked_the_others_record_is_not_proposed_to_a_session_it_overlaps_less()
    {
        var session = Done(18, 0, minutes: 60);
        var next = Done(19, 0, minutes: 60);
        var linked = Watch(18, 5, 52, linked: session.Id);
        var twin = Watch(18, 6, 51) with { Provider = "garmin" };

        Assert.Empty(Match([session, next], linked, twin));
        // Alone, or for the workout of that next session, the proposal is made.
        Assert.Equal(twin.Id, Match([next], twin)[next.Id]);
        var after = Watch(19, 3, 50) with { Provider = "garmin" };
        Assert.Equal(after.Id, Match([session, next], linked, twin, after)[next.Id]);
        // Another workout of the same watch is no record of the linked session.
        Assert.Equal(next.Id, Assert.Single(Match([session, next], linked, twin with { Provider = "polar" })).Key);
    }
}
