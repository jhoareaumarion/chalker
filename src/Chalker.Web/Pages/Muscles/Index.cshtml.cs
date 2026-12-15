using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Muscles;

/// <summary>
/// The muscle review (#386, ADR 0039): what the home tile opens. For now my estimated muscle fatigue from the last days
/// (#374); the volume of each muscle follows (#387).
/// </summary>
internal sealed class MusclesModel(Clock clock, ChalkerDbContext db, MovementCatalogue movements, ChalkerSettings settings) : PageModel
{
    /// <summary>Null when no muscle is estimated fatigued.</summary>
    public MuscleLevels? Fatigue { get; private set; }

    public async Task OnGetAsync()
    {
        var today = DateOnly.FromDateTime((await clock.Now()).DateTime);
        Fatigue = await EstimateFatigue(today);
    }

    /// <summary>From my done sessions of the last days; a plan has worked no muscle yet (ADR 0029).</summary>
    private async Task<MuscleLevels?> EstimateFatigue(DateOnly today)
    {
        var first = today.AddDays(1 - MuscleFatigue.Days);
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => !s.IsPlanned && s.PerformedOn >= first && s.PerformedOn <= today)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .ToListAsync();
        if (sessions.Count == 0)
        {
            return null;
        }

        var map = await SessionMap.Load(db, movements, settings.WarmupEnabled);
        return MuscleFatigue.Of(sessions.Select(s => (s.PerformedOn, map.Scores(s.Parts, s.PerformedOn))), today);
    }
}
