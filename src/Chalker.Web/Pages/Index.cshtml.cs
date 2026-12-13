using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Skills;
using Chalker.Web.Resources;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages;

/// <summary>My dashboard: how far along I am in the skills (#42), what is within reach and what I unlocked last (#168).</summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text) : PageModel
{
    /// <summary>How many of the latest achievements the page lists (#42).</summary>
    private const int Latest = 5;

    public DateTimeOffset Today { get; private set; }

    public int Total => catalogue.All.Count;

    public int Achieved { get; private set; }

    /// <summary>The skills available to me, each with its family.</summary>
    public IReadOnlyList<SkillRow> ToDo { get; private set; } = [];

    /// <summary>My latest achievements, newest first, each with its date.</summary>
    public IReadOnlyList<(Skill Skill, DateOnly On)> Recent { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = clock.Now;

        var saved = await db.SkillAchievements.OrderByDescending(a => a.AchievedOn).ThenByDescending(a => a.CreatedAt).ToListAsync();
        // A skill no longer in the tree is not shown (#29).
        var known = saved.Where(a => catalogue.Find(a.SkillKey) is not null).ToList();
        var achieved = known.Select(a => a.SkillKey).ToHashSet(StringComparer.Ordinal);

        Achieved = achieved.Count;
        Recent = [.. known.Take(Latest).Select(a => (catalogue.Get(a.SkillKey), a.AchievedOn))];
        ToDo =
        [
            .. catalogue.All
                .Where(s => SkillCatalogue.StateOf(s, achieved) == SkillState.Available)
                .Select(s => new SkillRow(s, SkillState.Available, text[$"Family.{s.Family}"], ShowState: false)),
        ];
    }
}
