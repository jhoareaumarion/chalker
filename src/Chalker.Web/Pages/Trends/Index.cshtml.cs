using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Trends;

/// <summary>
/// « Tendances » (#911, ADR 0061 section 6, mockup #910): the weekly session load against the mean of the 4 weeks
/// before, with the week's sessions without load; with a watch app connected, the weekly cardio dose of the linked
/// workouts, the nights' 7-day gaps over the weekly load, and the sleep of the last weeks. Without a watch app, the load
/// alone, and nothing about watches. Weeks run Monday to Sunday in the athlete's zone. Only the athlete's own sessions,
/// workouts and nights are read (ADR 0005); nothing is stored.
/// </summary>
internal sealed class TrendsModel(ChalkerDbContext db, Clock clock) : PageModel
{
    public DateOnly Today { get; private set; }

    public LoadTrend Load { get; private set; } = null!;

    /// <summary>A watch app is connected: the dose, the nights and the sleep may show.</summary>
    public bool Watch { get; private set; }

    /// <summary>The nights' points of the chart; null while the bands are not active today.</summary>
    public IReadOnlyList<NightGaps>? Nights { get; private set; }

    /// <summary>The sleep of the last full weeks, last week first; empty without enough nights.</summary>
    public IReadOnlyList<SleepWeek> Sleep { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = await clock.Today();
        var first = Domain.Trends.FirstDay(Today);
        Watch = await db.ConnectedWatch(User.AthleteId()!.Value) is not null;

        var done = db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn <= Today);
        var firstDone = await done.MinAsync(s => (DateOnly?)s.PerformedOn);
        var sessions = await done.Where(s => s.PerformedOn >= first)
            .Select(s => new { s.Id, s.PerformedOn, s.Rpe, s.DurationSeconds, s.DurationSource })
            .ToListAsync();
        // The workout linked to a session counts its duration in the load (#901), with or without a watch app.
        IReadOnlyDictionary<Guid, Workout> linked = sessions.Count > 0 ? await db.LinkedWorkouts([.. sessions.Select(s => s.Id)]) : new Dictionary<Guid, Workout>();
        Load = Domain.Trends.Load(
            sessions.Select(s =>
            {
                var workout = linked.GetValueOrDefault(s.Id);
                var duration = SessionLoad.Counted(s.DurationSeconds, s.DurationSource, workout?.DurationSeconds);
                return new TrendSession(s.PerformedOn, SessionLoad.Of(s.Rpe, duration?.Seconds), Watch ? CardioDose.Of(workout?.ZoneSeconds) : null);
            }),
            Today,
            firstDone);

        if (!Watch)
        {
            return;
        }

        // The first day's bands read the 35 nights before it.
        var since = first.AddDays(-(NightBands.RecentNights + NightBands.BaselineNights));
        var nights = await db.Nights.AsNoTracking().Where(n => n.WakeDate > since && n.WakeDate <= Today).ToListAsync();
        var points = Domain.Trends.Nights(nights, Today);
        Nights = points[^1].Rmssd is null ? null : points;
        Sleep = Domain.Trends.Sleep(nights, Today, await clock.Zone());
    }
}
