using Chalker.Domain;
using Chalker.Web.Operations;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal static class WorkoutQueries
{
    /// <summary>Around a session, the days read: a session lasts a day at most, and a workout overlaps it on either side.</summary>
    private const int Days = 2;

    /// <summary>How far back the list of workouts to associate goes (#902, ADR 0061 section 4): what Polar gives.</summary>
    public const int ListDays = 30;

    /// <summary>
    /// The watch apps the athlete has connected, through which workouts are proposed (#902, ADR 0061 section 8); null
    /// without one, and then nothing about watches shows. A scale is not a watch.
    /// </summary>
    public static async Task<ConnectedWatches?> ConnectedWatch(this ChalkerDbContext db, Guid athleteId)
    {
        var athlete = await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == athleteId);
        return athlete is not null && WearableApp.Watches.Where(w => w.ConnectedAtOf(athlete) is not null).ToList() is { Count: > 0 } apps ? new(apps) : null;
    }

    /// <summary>
    /// The workout proposed to a done session (#898, ADR 0061 section 4), for the athlete signed in: none for a plan, a
    /// session at 00:00, a session already linked, or when no workout overlaps it.
    /// </summary>
    public static async Task<Workout?> ProposedWorkout(this ChalkerDbContext db, Guid sessionId, TimeZoneInfo zone)
    {
        var day = await db.Sessions.AsNoTracking().Where(s => s.Id == sessionId).Select(s => (DateOnly?)s.PerformedOn).SingleOrDefaultAsync();
        return day is { } on && (await db.ProposedWorkouts(on, on, zone)).TryGetValue(sessionId, out var proposed) ? proposed : null;
    }

    /// <summary>
    /// The workouts proposed to the done sessions from <paramref name="first"/> to <paramref name="last"/>, by session
    /// (#902): the sessions and workouts around them are read too, since another session closer to a workout's start
    /// takes it.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, Workout>> ProposedWorkouts(this ChalkerDbContext db, DateOnly first, DateOnly last, TimeZoneInfo zone, MatchedSession? run = null)
    {
        var (from, to) = (first.AddDays(-Days), last.AddDays(Days));
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => s.PerformedOn >= from && s.PerformedOn <= to)
            .Select(s => new MatchedSession(s.Id, s.PerformedOn, s.PerformedAt, s.DurationSeconds, s.IsPlanned))
            .ToListAsync();
        if (run is not null)
        {
            sessions = [.. sessions.Where(s => s.Id != run.Id), run];
        }

        if (sessions.Count == 0)
        {
            return new Dictionary<Guid, Workout>();
        }

        var ids = sessions.Select(s => s.Id).ToList();
        var after = WorkoutMatching.Start(new(Guid.Empty, from, TimeOnly.MinValue, null, false), zone).ToUniversalTime();
        var before = WorkoutMatching.Start(new(Guid.Empty, to.AddDays(1), TimeOnly.MinValue, null, false), zone).ToUniversalTime();
        var workouts = await db.Workouts.AsNoTracking()
            .Where(w => (w.StartsAt >= after && w.StartsAt <= before) || (w.SessionId != null && ids.Contains(w.SessionId.Value)))
            .ToListAsync();
        var proposals = WorkoutMatching.Proposals(
            sessions,
            workouts.Select(w => new MatchedWorkout(w.Id, w.StartsAt, w.EndsAt, w.SessionId, w.DismissedSessionId, w.Provider, w.ZoneSeconds is not null)),
            zone);
        var shown = sessions.Where(s => s.PerformedOn >= first && s.PerformedOn <= last).Select(s => s.Id).ToHashSet();
        var byId = workouts.ToDictionary(w => w.Id);
        return proposals.Where(p => shown.Contains(p.Key)).ToDictionary(p => p.Key, p => byId[p.Value]);
    }

    /// <summary>
    /// The workout to offer at the end of a run (#903, ADR 0061 section 4, view 3): the one the plan would be proposed
    /// once done as it was run, from <paramref name="started"/> to <paramref name="ended"/>, by the rules of a done session.
    /// </summary>
    public static async Task<Workout?> RunWorkout(this ChalkerDbContext db, Guid sessionId, DateTimeOffset started, DateTimeOffset ended, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(started, zone).DateTime;
        var seconds = (ended - started).TotalSeconds;
        var run = new MatchedSession(sessionId, DateOnly.FromDateTime(local), new TimeOnly(local.Hour, local.Minute), seconds is > 0 and <= 86400 ? (int)seconds : null, false);
        return (await db.ProposedWorkouts(run.PerformedOn, run.PerformedOn, zone, run)).GetValueOrDefault(sessionId);
    }

    /// <summary>The workouts linked to these sessions, by session.</summary>
    public static async Task<IReadOnlyDictionary<Guid, Workout>> LinkedWorkouts(this ChalkerDbContext db, IReadOnlyCollection<Guid> sessionIds) =>
        await db.Workouts.AsNoTracking()
            .Where(w => w.SessionId != null && sessionIds.Contains(w.SessionId.Value))
            .ToDictionaryAsync(w => w.SessionId!.Value);

    /// <summary>The workouts linked to no session, of the last <see cref="ListDays"/> days, newest first (#902).</summary>
    public static Task<List<Workout>> UnlinkedWorkouts(this ChalkerDbContext db, DateTimeOffset now)
    {
        var since = now.ToUniversalTime().AddDays(-ListDays);
        return db.Workouts.AsNoTracking()
            .Where(w => w.SessionId == null && w.StartsAt >= since)
            .OrderByDescending(w => w.StartsAt).ThenBy(w => w.Id)
            .ToListAsync();
    }
}
