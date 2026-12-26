using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Skills;

/// <summary>Change the date or note of my achievement (#37). Without one of mine there is nothing to find (ADR 0005).</summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class EditModel(ChalkerDbContext db, SkillCatalogue catalogue, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common, Clock clock, TimeProvider time) : PageModel
{
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    public Skill Skill { get; private set; } = null!;

    /// <summary>The state of the achievement the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>What to say when it changed since.</summary>
    public string? Conflict { get; private set; }

    /// <summary>The level of the achievement, named by the form to recreate one removed meanwhile (#200).</summary>
    public int Position { get; private set; }

    public IReadOnlyList<SkillAchievementError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public AchievementForm Form => new(Date, Note, Today, Errors);

    public async Task<IActionResult> OnGetAsync(string key)
    {
        if (await Find(key) is not { } achievement)
        {
            return NotFound();
        }

        Version = EntryVersion.Of(achievement.UpdatedAt);
        Date = achievement.AchievedOn;
        Note = achievement.Note;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string key)
    {
        if (await Find(key) is not { } achievement)
        {
            return NotFound();
        }

        var (input, errors) = SkillAchievementInput.Validate(Date, Note, Today);
        if (input is null)
        {
            Errors = errors;
            return Page();
        }

        if (EntryVersion.Changed(Version, achievement.UpdatedAt))
        {
            (Conflict, Version) = (common["Conflict.Saved", $"{achievement.AchievedOn.ToString(common["Date.Long"], System.Globalization.CultureInfo.CurrentCulture)}{(achievement.Note is { } saved ? $" · {saved}" : "")}"], EntryVersion.Of(achievement.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
        }

        achievement.Correct(input, time.GetUtcNow());
        await db.SaveChangesAsync();
        return Redirect($"/skills/{key}");
    }

    private async Task<SkillAchievement?> Find(string key)
    {
        if (catalogue.Find(key) is not { } skill)
        {
            return null;
        }

        Skill = skill;
        Today = await clock.Today();
        var achievement = await db.SkillAchievements.SingleOrDefaultAsync(a => a.SkillKey == key);
        Position = achievement is null ? 0 : skill.Levels.Count(l => l <= achievement.Level);
        return achievement;
    }
}
