using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Trends;

/// <summary>
/// What « Tendances » (#911) and the home page's section (#912) both read: the load of the last 7 days and the nights, worked out once
/// here. Only the athlete's own sessions, workouts and nights are read (ADR 0005); nothing is stored.
/// </summary>
internal static class TrendQueries
{
    /// <summary>What a linked workout gave a block of 7 days: its duration in the session's load, or its cardio dose.</summary>
    public sealed record FromWatch(DateOnly Day, string Provider, bool InLoad, bool InDose);

    /// <summary>
    /// The loads, by blocks of 7 days ending today, of the done sessions up to <paramref name="today"/>; with <paramref name="watch"/>, the cardio dose of the linked workouts too.
    /// With them, what linked workouts gave, which the source line names (ADR 0062 section 6).
    /// </summary>
    public static async Task<(LoadTrend Trend, IReadOnlyList<FromWatch> Watched)> Load(ChalkerDbContext db, DateOnly today, bool watch)
    {
        var first = Domain.Trends.FirstDay(today);
        var done = db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn <= today);
        var firstDone = await done.MinAsync(s => (DateOnly?)s.PerformedOn);
        var sessions = await done.Where(s => s.PerformedOn >= first)
            .Select(s => new { s.Id, s.PerformedOn, s.Rpe, s.DurationSeconds, s.DurationSource })
            .ToListAsync();
        // The workout linked to a session counts its duration in the load (#901), with or without a watch app.
        IReadOnlyDictionary<Guid, Workout> linked = sessions.Count > 0 ? await db.LinkedWorkouts([.. sessions.Select(s => s.Id)]) : new Dictionary<Guid, Workout>();
        var watched = new List<FromWatch>();
        var counted = sessions.Select(s =>
        {
            var workout = linked.GetValueOrDefault(s.Id);
            var duration = SessionLoad.Counted(s.DurationSeconds, s.DurationSource, workout?.DurationSeconds);
            var (load, dose) = (SessionLoad.Of(s.Rpe, duration?.Seconds), watch ? CardioDose.Of(workout?.ZoneSeconds) : null);
            if (workout is not null)
            {
                watched.Add(new FromWatch(s.PerformedOn, workout.Provider, load is not null && duration?.Origin == DurationOrigin.Watch, dose is not null));
            }

            return new TrendSession(s.PerformedOn, load, dose);
        }).ToList();
        return (Domain.Trends.Load(counted, today, firstDone), watched);
    }

    /// <summary>The nights from the bands' history of <paramref name="first"/> to <paramref name="today"/>.</summary>
    public static async Task<List<Night>> NightsSince(ChalkerDbContext db, DateOnly first, DateOnly today)
    {
        // The first day's bands read the nights before it.
        var since = first.AddDays(-(NightBands.RecentNights + NightBands.BaselineNights));
        return await db.Nights.AsNoTracking().Where(n => n.WakeDate > since && n.WakeDate <= today).ToListAsync();
    }

    /// <summary>The nights as the page « Tendances » reads them today; null before the bands are active.</summary>
    public static async Task<NightReading?> Tonight(ChalkerDbContext db, DateOnly today) =>
        NightBands.Read(await NightsSince(db, today, today), today);
}
