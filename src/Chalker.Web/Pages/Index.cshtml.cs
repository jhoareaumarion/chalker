using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Skills;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages;

/// <summary>My dashboard: where I stand in the skills and what is within reach (#176).</summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text) : PageModel
{
    public DateTimeOffset Today { get; private set; }

    /// <summary>My level: the top of each branch I climbed, each with its family.</summary>
    public IReadOnlyList<SkillRow> Level { get; private set; } = [];

    /// <summary>The skills available to me, each with its family.</summary>
    public IReadOnlyList<SkillRow> ToDo { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = clock.Now;

        var saved = await db.SkillAchievements.Select(a => a.SkillKey).ToListAsync();
        // A skill no longer in the tree is not shown (#29).
        var achieved = saved.Where(key => catalogue.Find(key) is not null).ToHashSet(StringComparer.Ordinal);

        Level = [.. catalogue.Level(achieved).Select(s => Row(s, SkillState.Achieved))];
        ToDo = [.. catalogue.All.Where(s => SkillCatalogue.StateOf(s, achieved) == SkillState.Available).Select(s => Row(s, SkillState.Available))];
    }

    private SkillRow Row(Skill skill, SkillState state) => new(skill, state, text[$"Family.{skill.Family}"], ShowState: false);
}
