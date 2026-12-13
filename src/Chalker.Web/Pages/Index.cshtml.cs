using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>My dashboard. Its Skills section has one tile per family: my level there and what to work on (#176).</summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue) : PageModel
{
    /// <summary>A family on the home page: its progress, my level in it and its available skills, in tree order.</summary>
    public sealed record FamilyTile(string Key, int Achieved, int Total, IReadOnlyList<Skill> Level, IReadOnlyList<Skill> ToDo);

    public DateTimeOffset Today { get; private set; }

    public int Achieved { get; private set; }

    public int Total => catalogue.All.Count;

    public IReadOnlyList<FamilyTile> Families { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = await clock.Now();

        var saved = await db.SkillAchievements.Select(a => a.SkillKey).ToListAsync();
        // A skill no longer in the tree is not shown (#29).
        var achieved = saved.Where(key => catalogue.Find(key) is not null).ToHashSet(StringComparer.Ordinal);
        var level = catalogue.Level(achieved).ToList();

        Achieved = achieved.Count;
        Families =
        [
            .. catalogue.Families.Select(f => new FamilyTile(
                f.Key,
                f.Skills.Count(s => achieved.Contains(s.Key)),
                f.Skills.Count,
                [.. level.Where(s => s.Family == f.Key)],
                [.. f.Skills.Where(s => SkillCatalogue.StateOf(s, achieved) == SkillState.Available)])),
        ];
    }
}
