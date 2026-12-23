using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Which workout is proposed to which session (ADR 0061 section 4): <see cref="WorkoutMatching"/>.</summary>
internal sealed class WorkoutMatchings : Subject
{
    private const string Paris = "Europe/Paris";

    private static readonly DateOnly Day = new(2026, 12, 15);

    private static readonly MatchedSession Evening = Done("Evening", 18, 0, 60);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing", [], []);
        yield return Of("A session without a workout", [Evening], []);
        yield return Of("A workout without a session", [], [Watch("Watch", 18, 5, 52)]);
        yield return Of("Within the session", [Evening], [Watch("Watch", 18, 5, 52)]);
        yield return Of("In the zone of the athlete, New York", [Evening], [Watch("Watch", 18, 5, 52)], "America/New_York");
        yield return Of("In the zone of the athlete, five hours later", [Evening], [Watch("Watch", 23, 5, 52)], "America/New_York");

        // The session runs from 18:00 to 19:00, widened to 17:30 and 19:30.
        yield return Of("A second into the margin before", [Evening], [Watch("Watch", 17, 0, 30) with { EndsAt = At(17, 30).AddSeconds(1) }]);
        yield return Of("Ending where the margin starts", [Evening], [Watch("Watch", 17, 0, 30)]);
        yield return Of("A second into the margin after", [Evening], [Watch("Watch", 19, 29, 10) with { StartsAt = At(19, 30).AddSeconds(-1) }]);
        yield return Of("Starting where the margin ends", [Evening], [Watch("Watch", 19, 30, 10)]);
        foreach (var seconds in new int?[] { null, 0, -60 })
        {
            yield return Of($"Without a duration ({seconds?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}), two hours and the margin", [Evening with { DurationSeconds = seconds }], [Watch("Watch", 20, 29, 30)]);
            yield return Of($"Without a duration ({seconds?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}), after them", [Evening with { DurationSeconds = seconds }], [Watch("Watch", 20, 30, 30)]);
        }

        yield return Of("A plan", [Evening with { IsPlanned = true }], [Watch("Watch", 18, 5, 52)]);
        yield return Of("A session at 00:00, of unknown time", [Done("Night", 0, 0, 60)], [Watch("Watch", 0, 5, 52)]);
        yield return Of("A session at 00:01", [Done("Night", 0, 1, 60)], [Watch("Watch", 0, 5, 52)]);
        yield return Of("A session of the evening before, past midnight", [Done("Late", 23, 30, 90, Day.AddDays(-1))], [Watch("Watch", 0, 5, 52)]);
        yield return Of("The same time the day before", [Evening with { PerformedOn = Day.AddDays(-1) }], [Watch("Watch", 18, 5, 52)]);

        var (morning, noon) = (Done("Morning", 10, 0, 180), Done("Noon", 12, 30, 60));
        yield return Of("Of two sessions it overlaps, the closest start", [morning, noon], [Watch("Watch", 12, 50, 30)]);
        yield return Of("Of two sessions it overlaps, the closest start is after it", [morning, noon], [Watch("Watch", 11, 20, 60)]);
        yield return Of("The closest dismissed, the other gets it", [morning, noon], [Watch("Watch", 12, 50, 30) with { DismissedSessionId = noon.Id }]);
        yield return Of("Dismissed for the only session", [Evening], [Watch("Watch", 18, 5, 52) with { DismissedSessionId = Evening.Id }]);
        yield return Of("Dismissed for another session", [Evening], [Watch("Watch", 18, 5, 52) with { DismissedSessionId = noon.Id }]);
        yield return Of("Two sessions, each its workout", [Evening, morning], [Watch("Late", 18, 10, 45), Watch("Early", 10, 5, 50)]);

        // As far from both starts: the earlier session; of the same start, the smaller id.
        yield return Of("As far from two sessions, the later given first", [Done("After", 18, 20, 60), Done("Before", 18, 0, 60)], [Watch("Watch", 18, 10, 30)]);
        yield return Of("As far from two sessions, the later of the smaller id", [Done("After", 18, 0, 60), Done("Before", 18, 20, 60)], [Watch("Watch", 18, 10, 30)]);
        foreach (var (name, first, second) in new[] { ("one order", "Twin A", "Twin B"), ("the other order", "Twin B", "Twin A") })
        {
            yield return Of($"Two sessions of the same start, in {name}", [Done(first, 18, 0, 60), Done(second, 18, 0, 60)], [Watch("Watch", 18, 5, 52)]);
            yield return Of($"Two workouts of the same start, in {name}", [Evening], [Watch(first, 18, 5, 52), Watch(second, 18, 5, 40)]);
        }

        yield return Of("Of two workouts, the closest, given last", [Evening], [Watch("Warm-up", 17, 40, 15), Watch("WOD", 18, 5, 40)]);
        yield return Of("Two workouts as far before and after, the earlier one", [Evening], [Watch("After", 18, 5, 40), Watch("Before", 17, 55, 40)]);
        yield return Of("Two workouts as far before and after, the later one of the smaller id", [Evening], [Watch("After", 17, 55, 40), Watch("Before", 18, 5, 40)]);
        yield return Of("Within the same minute and without zones, 10 seconds closer", [Evening], [Watch("Before", 17, 54, 40) with { StartsAt = At(17, 54).AddSeconds(40) }, Watch("After", 18, 5, 40) with { StartsAt = At(18, 5).AddSeconds(10) }]);
        yield return Of("A second workout stays free, even near another session", [Evening, Done("Next", 19, 40, 60)], [Watch("First", 18, 5, 30), Watch("Second", 18, 40, 30)]);
        yield return Of("Within the same minute, the one with its zones", [Evening], [Watch("Polar", 18, 5, 52), Garmin(18, 5, 52, 40)]);
        yield return Of("Within the same minute, both with their zones", [Evening], [Garmin(18, 5, 52, 40), Watch("Polar", 18, 5, 52) with { HasZones = true }]);
        yield return Of("Within the same minute, both without", [Evening], [Garmin(18, 5, 52, 40) with { HasZones = false }, Watch("Polar", 18, 5, 52)]);
        yield return Of("A minute closer wins over the zones", [Evening], [Garmin(18, 5, 52, 40), Watch("Polar", 18, 4, 52)]);
        yield return Of("40 seconds closer but another minute wins over the zones", [Evening], [Garmin(18, 5, 52, 10), Watch("Polar", 18, 4, 52) with { StartsAt = At(18, 4).AddSeconds(30) }]);

        var next = Done("Next", 19, 0, 60);
        var linked = Watch("Linked", 18, 5, 52) with { SessionId = Evening.Id };
        yield return Of("A linked session gets nothing else", [Evening], [linked, Watch("Free", 18, 10, 50)]);
        yield return Of("A linked workout is not proposed to another session", [Evening, Done("Other", 18, 30, 60)], [linked]);
        yield return Of("The free workout of the same watch goes to the other session", [Evening, Done("Other", 18, 30, 60)], [linked, Watch("Free", 18, 10, 50)]);
        var twin = Garmin(18, 6, 51);
        yield return Of("The record of another watch is not proposed to the next session", [Evening, next], [linked, twin]);
        yield return Of("The record of another watch, without the linked session", [next], [linked, twin]);
        yield return Of("The next session gets its own workout from the other watch", [Evening, next], [linked, twin, Garmin(19, 3, 50) with { Id = MadeUp.Id("Garmin after") }]);
        yield return Of("As much of both sessions recorded by the other watch", [Evening, next], [linked, Garmin(18, 30, 60)]);
        yield return Of("A second less of the next session than of the linked one", [Evening, next], [linked, Garmin(18, 30, 60, -1)]);
        yield return Of("Another watch after the linked workout", [Evening, next], [linked with { EndsAt = At(18, 20) }, Garmin(18, 20, 50)]);
        yield return Of("Another watch before the linked workout", [Done("Before", 17, 0, 60), Evening], [linked with { StartsAt = At(18, 20) }, Garmin(17, 25, 55)]);
        yield return Of("Another watch before the linked workout, more on its session", [Done("Before", 17, 0, 60), Evening], [linked with { StartsAt = At(18, 20) }, Garmin(17, 50, 30)]);
        yield return Of("A plan linked by mistake still counts as recorded", [Evening with { IsPlanned = true }, next], [linked, twin]);

        // The clocks go from 2:00 to 3:00 on 29 March 2026, and from 3:00 back to 2:00 on 25 October.
        yield return Of("In the hour that comes twice, the second one", [Done("Night", 2, 30, 30, new(2026, 10, 25))], [Utc("First", "2026-10-25T00:30:00Z", 5), Utc("Second", "2026-10-25T01:30:00Z", 5)]);
        yield return Of("In the hour that is skipped", [Done("Night", 2, 30, 30, new(2026, 3, 29))], [Utc("Before", "2026-03-29T00:30:00Z", 5), Utc("After", "2026-03-29T01:30:00Z", 5)]);
    }

    private static DateTimeOffset At(int hour, int minute) => new(Day.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.FromHours(1));

    /// <summary>A done session at that time on the clock.</summary>
    private static MatchedSession Done(string name, int hour, int minute, int? minutes, DateOnly? on = null) =>
        new(MadeUp.Id(name), on ?? Day, new TimeOnly(hour, minute), minutes * 60, false);

    /// <summary>A workout of a Polar at that time in Paris.</summary>
    private static MatchedWorkout Watch(string name, int hour, int minute, int minutes) =>
        new(MadeUp.Id(name + " workout"), At(hour, minute), At(hour, minute).AddMinutes(minutes), null, null);

    private static MatchedWorkout Garmin(int hour, int minute, int minutes, int seconds = 0) =>
        Watch("Garmin", hour, minute, minutes) with { StartsAt = At(hour, minute).AddSeconds(seconds), Provider = "garmin", HasZones = true };

    private static MatchedWorkout Utc(string name, string startsAt, int minutes)
    {
        var start = DateTimeOffset.Parse(startsAt, System.Globalization.CultureInfo.InvariantCulture);
        return new(MadeUp.Id(name + " workout"), start, start.AddMinutes(minutes), null, null);
    }

    private static Case Of(string name, MatchedSession[] sessions, MatchedWorkout[] workouts, string zone = Paris) =>
        new(name, new { sessions, workouts, zone }, () => WorkoutMatching.Proposals(sessions, workouts, TimeZoneInfo.FindSystemTimeZoneById(zone)));
}
