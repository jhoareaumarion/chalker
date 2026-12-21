namespace Chalker.Domain;

/// <summary>A session as the matching sees it: its date and wall-clock time in the athlete's zone (ADR 0018, 0043).</summary>
public sealed record MatchedSession(Guid Id, DateOnly PerformedOn, TimeOnly PerformedAt, int? DurationSeconds, bool IsPlanned);

/// <summary>A workout as the matching sees it, with its link and its dismissed proposal.</summary>
public sealed record MatchedWorkout(Guid Id, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? SessionId, Guid? DismissedSessionId);

/// <summary>
/// Which workout is proposed to which done session (#898, ADR 0061 section 4). The athlete confirms; nothing is linked
/// here, and nothing of it is stored: the proposals are worked out again on each view.
/// <list type="bullet">
/// <item>A done session spans from its date and time, in the athlete's zone, for its duration, or
/// <see cref="DefaultDuration"/> without one, widened by <see cref="Margin"/> on each side for a watch started or
/// stopped late. A workout whose times overlap that span may be proposed to it.</item>
/// <item>A plan, and a session at 00:00 (saved before ADR 0018, so of unknown time), are never proposed a workout.</item>
/// <item>A workout is proposed only to the session whose start is closest to its own, among those it overlaps; a
/// session gets only the closest of the workouts proposed to it.</item>
/// <item>A linked workout and a linked session get no proposal (one workout per session, one session per workout); a
/// dismissed proposal is not made again to that session.</item>
/// </list>
/// </summary>
public static class WorkoutMatching
{
    /// <summary>The span of a session without a duration of its own.</summary>
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromHours(2);

    /// <summary>The widening on each side of a session's span.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromMinutes(30);

    /// <summary>The proposals: for each session proposed a workout, that workout.</summary>
    public static IReadOnlyDictionary<Guid, Guid> Proposals(IEnumerable<MatchedSession> sessions, IEnumerable<MatchedWorkout> workouts, TimeZoneInfo zone)
    {
        var all = workouts.ToList();
        var linked = all.Where(w => w.SessionId is not null).Select(w => w.SessionId!.Value).ToHashSet();
        var candidates = sessions
            .Where(s => !s.IsPlanned && s.PerformedAt != TimeOnly.MinValue && !linked.Contains(s.Id))
            .Select(s => (Session: s, Start: Start(s, zone)))
            .OrderBy(s => s.Start).ThenBy(s => s.Session.Id)
            .ToList();

        // Each free workout chooses the closest session it overlaps, then each session keeps the closest workout.
        var chosen = all
            .Where(w => w.SessionId is null)
            .Select(w => (Workout: w, Choice: candidates
                .Where(c => c.Session.Id != w.DismissedSessionId && Overlaps(w, c.Session, c.Start))
                .Select(c => (c.Session.Id, Distance: (w.StartsAt - c.Start).Duration()))
                .OrderBy(c => c.Distance)
                .FirstOrDefault()))
            .Where(w => w.Choice.Id != Guid.Empty);
        return chosen
            .GroupBy(w => w.Choice.Id)
            .ToDictionary(g => g.Key, g => g.OrderBy(w => w.Choice.Distance).ThenBy(w => w.Workout.StartsAt).ThenBy(w => w.Workout.Id).First().Workout.Id);
    }

    /// <summary>The start of a session: its wall-clock time on its date, in the athlete's zone.</summary>
    public static DateTimeOffset Start(MatchedSession session, TimeZoneInfo zone)
    {
        var local = session.PerformedOn.ToDateTime(session.PerformedAt, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static bool Overlaps(MatchedWorkout workout, MatchedSession session, DateTimeOffset start)
    {
        var duration = session.DurationSeconds is int seconds and > 0 ? TimeSpan.FromSeconds(seconds) : DefaultDuration;
        return workout.StartsAt < start + duration + Margin && workout.EndsAt > start - Margin;
    }
}
