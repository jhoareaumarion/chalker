using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// Clear my level on a skill after confirmation (#37, #15). The states that follow from it are derived, so nothing else
/// changes.
/// </summary>
internal sealed class RemoveModel(ChalkerDbContext db, SkillCatalogue catalogue) : PageModel
{
    public Skill Skill { get; private set; } = null!;

    public SkillAchievement Achievement { get; private set; } = null!;

    public int Level { get; private set; }

    /// <summary>The state the skill returns to.</summary>
    public SkillState After { get; private set; }

    /// <summary>A full unlock that other skills come after: they may lock again.</summary>
    public bool HasFollowers { get; private set; }

    public async Task<IActionResult> OnGetAsync(string key) => await Find(key) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(string key)
    {
        if (!await Find(key))
        {
            return NotFound();
        }

        db.SkillAchievements.Remove(Achievement);
        await db.SaveChangesAsync();
        return Redirect($"/skills/{key}");
    }

    private async Task<bool> Find(string key)
    {
        if (catalogue.Find(key) is not { } skill || await db.SkillAchievements.SingleOrDefaultAsync(a => a.SkillKey == key) is not { } achievement)
        {
            return false;
        }

        Skill = skill;
        Achievement = achievement;
        var progress = await db.SkillProgress(catalogue);
        Level = progress.LevelOf(skill)!.Value;
        After = skill.Requires.All(progress.Achieved.Contains) ? SkillState.Available : SkillState.Locked;
        HasFollowers = progress.Achieved.Contains(key) && catalogue.LeadsTo(key).Any();
        return true;
    }
}
