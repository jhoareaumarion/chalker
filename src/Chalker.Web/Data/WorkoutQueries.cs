using Chalker.Domain;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal static class WorkoutQueries
{
    /// <summary>Around a session, the days read: a session lasts a day at most, and a workout overlaps it on either side.</summary>
    private const int Days = 2;

    /// <summary>
    /// The workout proposed to a done session (#898, ADR 0061 section 4), for the athlete signed in: none for a plan, a
    /// session at 00:00, a session already linked, or when no workout overlaps it. The sessions and workouts around it
    /// are read too, since another session closer to a workout's start takes it.
    /// </summary>
    public static async Task<Workout?> ProposedWorkout(this ChalkerDbContext db, Guid sessionId, TimeZoneInfo zone)
    {
        var session = await db.Sessions.AsNoTracking().Where(s => s.Id == sessionId)
            .Select(s => new { s.PerformedOn, s.IsPlanned })
            .SingleOrDefaultAsync();
        if (session is null || session.IsPlanned)
        {
            return null;
        }

        var (from, to) = (session.PerformedOn.AddDays(-Days), session.PerformedOn.AddDays(Days));
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => s.PerformedOn >= from && s.PerformedOn <= to)
            .Select(s => new MatchedSession(s.Id, s.PerformedOn, s.PerformedAt, s.DurationSeconds, s.IsPlanned))
            .ToListAsync();
        var ids = sessions.Select(s => s.Id).ToList();
        var start = WorkoutMatching.Start(sessions.Single(s => s.Id == sessionId), zone).ToUniversalTime();
        var (after, before) = (start.AddDays(-Days), start.AddDays(Days));
        var workouts = await db.Workouts.AsNoTracking()
            .Where(w => (w.StartsAt >= after && w.StartsAt <= before) || (w.SessionId != null && ids.Contains(w.SessionId.Value)))
            .Select(w => new MatchedWorkout(w.Id, w.StartsAt, w.EndsAt, w.SessionId, w.DismissedSessionId))
            .ToListAsync();

        return WorkoutMatching.Proposals(sessions, workouts, zone).TryGetValue(sessionId, out var proposed)
            ? await db.Workouts.AsNoTracking().SingleAsync(w => w.Id == proposed)
            : null;
    }
}
