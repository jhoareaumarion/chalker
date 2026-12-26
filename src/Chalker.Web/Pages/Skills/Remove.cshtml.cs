using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// Clear my level on a skill after confirmation (#37, #15). The states that follow from it are derived, so nothing else
/// changes.
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class RemoveModel(ChalkerDbContext db, SkillCatalogue catalogue, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common) : PageModel
{
    public Skill Skill { get; private set; } = null!;

    /// <summary>The state of the achievement the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>What to say when it changed since.</summary>
    public string? Conflict { get; private set; }

    public SkillAchievement Achievement { get; private set; } = null!;

    public int Level { get; private set; }

    /// <summary>The state the skill returns to.</summary>
    public SkillState After { get; private set; }

    /// <summary>A full unlock that other skills come after: they may lock again.</summary>
    public bool HasFollowers { get; private set; }

    public async Task<IActionResult> OnGetAsync(string key)
    {
        if (!await Find(key))
        {
            return NotFound();
        }

        Version = EntryVersion.Of(Achievement.UpdatedAt);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string key)
    {
        if (!await Find(key))
        {
            // Already removed: what the phone asked for is done (#200).
            return EntryVersion.IsReplay(Request) && catalogue.Find(key) is not null ? Redirect($"/skills/{key}") : NotFound();
        }

        if (EntryVersion.Changed(Version, Achievement.UpdatedAt))
        {
            (Conflict, Version) = (common["Conflict.Saved", $"{Achievement.AchievedOn.ToString(common["Date.Long"], System.Globalization.CultureInfo.CurrentCulture)}{(Achievement.Note is { } saved ? $" · {saved}" : "")}"], EntryVersion.Of(Achievement.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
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
