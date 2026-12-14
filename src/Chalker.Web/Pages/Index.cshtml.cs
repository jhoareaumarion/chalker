using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>
/// My dashboard. Its Skills section has one tile per skillset: my level there and what to work on (#176). Under it, my
/// estimated muscle fatigue from the last days (#374).
/// </summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, MovementCatalogue movements, ChalkerSettings settings) : PageModel
{
    /// <summary>A skillset on the home page: its progress, my level in it and what to work on.</summary>
    public sealed record SkillsetTile(string Key, int Achieved, int Total, int Started, IReadOnlyList<Skill> Level, IReadOnlyList<ToDoSkill> ToDo);

    /// <summary>A skill to work on, with my best set when started.</summary>
    public sealed record ToDoSkill(Skill Skill, int? Best);

    public DateTimeOffset Today { get; private set; }

    public int Achieved { get; private set; }

    public int Total => catalogue.All.Count;

    public IReadOnlyList<SkillsetTile> Skillsets { get; private set; } = [];

    /// <summary>Null when no muscle is estimated fatigued.</summary>
    public MuscleLevels? Fatigue { get; private set; }

    public async Task OnGetAsync()
    {
        Today = await clock.Now();

        var progress = await db.SkillProgress(catalogue);
        var level = catalogue.Level(progress.Achieved).ToList();

        var id = User.AthleteId();
        var athlete = await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);

        Achieved = progress.Achieved.Count;
        Skillsets =
        [
            .. (athlete?.InMyOrder(catalogue.Skillsets) ?? catalogue.Skillsets).Select(f => new SkillsetTile(
                f.Key,
                f.Skills.Count(s => progress.Achieved.Contains(s.Key)),
                f.Skills.Count,
                f.Skills.Count(s => progress.Started.Contains(s.Key)),
                [.. level.Where(s => s.Skillset == f.Key)],
                // Started skills first, then the available ones, both in tree order.
                [.. f.Skills.Where(s => progress.Started.Contains(s.Key)).Concat(f.Skills.Where(s => progress.StateOf(s) == SkillState.Available))
                    .Select(s => new ToDoSkill(s, progress.LevelOf(s)))])),
        ];

        Fatigue = await EstimateFatigue(DateOnly.FromDateTime(Today.DateTime));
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
