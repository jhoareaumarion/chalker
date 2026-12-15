using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Muscles;

/// <summary>
/// The muscle review (#386, ADR 0039): what the home tile opens. My estimated muscle fatigue from the last days (#374)
/// and my volume of each muscle over the last 21 days (#387), both derived on each view from my done sessions; a plan
/// has worked no muscle yet (ADR 0029).
/// </summary>
internal sealed class MusclesModel(Clock clock, ChalkerDbContext db, MovementCatalogue movements, ChalkerSettings settings) : PageModel
{
    /// <summary>False until I have a done session: without one every muscle would read as untrained.</summary>
    public bool HasSessions { get; private set; }

    /// <summary>Null when no muscle is estimated fatigued.</summary>
    public MuscleLevels? Fatigue { get; private set; }

    /// <summary>The muscles by weekly volume; the ones it leaves out are in <see cref="Untouched"/>.</summary>
    public MuscleLevels Volume { get; private set; } = new([], [], []);

    public IReadOnlyList<string> Untouched { get; private set; } = [];

    /// <summary>The days the volume is averaged over; under <see cref="MuscleVolume.Days"/> it is provisional.</summary>
    public int HistoryDays { get; private set; }

    public bool Provisional => HistoryDays < MuscleVolume.Days;

    public async Task OnGetAsync()
    {
        var today = DateOnly.FromDateTime((await clock.Now()).DateTime);
        var firstDone = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned).MinAsync(s => (DateOnly?)s.PerformedOn);
        if (firstDone is not { } first)
        {
            return;
        }

        HasSessions = true;
        HistoryDays = MuscleVolume.HistoryDays(first, today);

        var from = today.AddDays(1 - MuscleVolume.Days);
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => !s.IsPlanned && s.PerformedOn >= from && s.PerformedOn <= today)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .ToListAsync();

        // Each session is scored with my records as of its date.
        var map = await SessionMap.Load(db, movements, settings.WarmupEnabled);
        var scores = sessions.Select(s => (s.PerformedOn, map.Scores(s.Parts, s.PerformedOn))).ToList();

        Fatigue = MuscleFatigue.Of(scores, today);
        var levels = MuscleVolume.Levels(MuscleVolume.Of(scores, today, HistoryDays));
        Volume = levels ?? Volume;
        Untouched = [.. MovementCatalogue.Muscles.Except(Volume.Principal).Except(Volume.Secondary).Except(Volume.Support)];
    }
}
