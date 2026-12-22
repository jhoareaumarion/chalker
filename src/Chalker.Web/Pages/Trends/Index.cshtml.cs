using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Trends;

/// <summary>
/// « Tendances » (#911, ADR 0061 section 6, mockup #910): the session load of the last 7 days (#1012, ADR 0064 section 5) against the
/// mean of the 4 blocks of 7 days before, with the sessions of the last 7 days without load; with a watch app connected, the cardio dose of the last 7 days of the linked
/// workouts, the nights' 7-day gaps over the load, and the sleep of the last weeks. Without a watch app, the load
/// alone, and nothing about watches. The sleep runs by weeks, Monday to Sunday in the athlete's zone. Only the athlete's own sessions,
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

    /// <summary>The watches of the workouts behind the loads and the dose (ADR 0062 section 6).</summary>
    public IReadOnlyList<string> LoadProviders { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = await clock.Today();
        var first = Domain.Trends.FirstDay(Today);
        Watch = await db.ConnectedWatch(User.AthleteId()!.Value) is not null;

        (Load, var watched) = await TrendQueries.Load(db, Today, Watch);
        LoadProviders = [.. watched.Where(w => w.InLoad || (w.InDose && w.Day >= Load.Current.Start)).Select(w => w.Provider).Distinct()];

        if (!Watch)
        {
            return;
        }

        var nights = await TrendQueries.NightsSince(db, first, Today);
        var points = Domain.Trends.Nights(nights, Today);
        Nights = points[^1].Rmssd is null ? null : points;
        Sleep = Domain.Trends.Sleep(nights, Today, await clock.Zone());
    }
}
