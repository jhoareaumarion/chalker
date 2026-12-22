namespace Chalker.Domain;

/// <summary>A session as the matching sees it: its date and wall-clock time in the athlete's zone (ADR 0018, 0043).</summary>
public sealed record MatchedSession(Guid Id, DateOnly PerformedOn, TimeOnly PerformedAt, int? DurationSeconds, bool IsPlanned);

/// <summary>A workout as the matching sees it, with its link, its dismissed proposal, its watch and whether it has its zones.</summary>
public sealed record MatchedWorkout(Guid Id, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? SessionId, Guid? DismissedSessionId, string Provider = WearableRecord.Polar, bool HasZones = false);

/// <summary>
/// Which workout is proposed to which done session (#898, ADR 0061 section 4). The athlete confirms; nothing is linked
/// here, and nothing of it is stored: the proposals are worked out again on each view.
/// <list type="bullet">
/// <item>A done session spans from its date and time, in the athlete's zone, for its duration, or
/// <see cref="DefaultDuration"/> without one, widened by <see cref="Margin"/> on each side for a watch started or
/// stopped late. A workout whose times overlap that span may be proposed to it.</item>
/// <item>A plan, and a session at 00:00 (saved before ADR 0018, so of unknown time), are never proposed a workout.</item>
/// <item>A workout is proposed only to the session whose start is closest to its own, among those it overlaps; a
/// session gets only the closest of the workouts proposed to it; within the same minute, the one with its zones first
/// (two watches recorded the session, #983, ADR 0062 section 5).</item>
/// <item>Once a session is linked to the workout of one watch, the record another watch made of it is not proposed to
/// a session it overlaps less.</item>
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
        var known = sessions.ToList();
        var candidates = known
            .Where(s => !s.IsPlanned && s.PerformedAt != TimeOnly.MinValue && !linked.Contains(s.Id))
            .Select(s => (Session: s, Start: Start(s, zone)))
            .OrderBy(s => s.Start).ThenBy(s => s.Session.Id)
            .ToList();

        // Each free workout chooses the closest session it overlaps, then each session keeps the closest workout.
        var chosen = all
            .Where(w => w.SessionId is null)
            .Select(w => (Workout: w, Choice: candidates
                .Where(c => c.Session.Id != w.DismissedSessionId && Overlaps(w, c.Session, c.Start) && Shared(w, c.Session) >= Recorded(w))
                .Select(c => (c.Session.Id, Distance: (w.StartsAt - c.Start).Duration()))
                .OrderBy(c => c.Distance)
                .FirstOrDefault()))
            .Where(w => w.Choice.Id != Guid.Empty);
        return chosen
            .GroupBy(w => w.Choice.Id)
            .ToDictionary(g => g.Key, g => g.OrderBy(w => (int)w.Choice.Distance.TotalMinutes).ThenBy(w => w.Workout.HasZones ? 0 : 1).ThenBy(w => w.Choice.Distance).ThenBy(w => w.Workout.StartsAt).ThenBy(w => w.Workout.Id).First().Workout.Id);

        // How much of a session that another watch's workout is linked to this one also recorded.
        TimeSpan Recorded(MatchedWorkout w) => all
            .Where(o => o.SessionId is not null && o.Provider != w.Provider && o.StartsAt < w.EndsAt && o.EndsAt > w.StartsAt)
            .Join(known, o => o.SessionId, s => s.Id, (_, s) => Shared(w, s))
            .DefaultIfEmpty(TimeSpan.Zero)
            .Max();

        // The time a workout and a session have in common, without the margin.
        TimeSpan Shared(MatchedWorkout w, MatchedSession s)
        {
            var start = Start(s, zone);
            var end = start + Length(s);
            var common = (w.EndsAt < end ? w.EndsAt : end) - (w.StartsAt > start ? w.StartsAt : start);
            return common > TimeSpan.Zero ? common : TimeSpan.Zero;
        }
    }

    /// <summary>The start of a session: its wall-clock time on its date, in the athlete's zone.</summary>
    public static DateTimeOffset Start(MatchedSession session, TimeZoneInfo zone)
    {
        var local = session.PerformedOn.ToDateTime(session.PerformedAt, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static bool Overlaps(MatchedWorkout workout, MatchedSession session, DateTimeOffset start)
    {
        return workout.StartsAt < start + Length(session) + Margin && workout.EndsAt > start - Margin;
    }

    private static TimeSpan Length(MatchedSession session) =>
        session.DurationSeconds is int seconds and > 0 ? TimeSpan.FromSeconds(seconds) : DefaultDuration;
}
