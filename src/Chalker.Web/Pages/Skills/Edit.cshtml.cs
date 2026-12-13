using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Skills;

/// <summary>Change the date or note of my achievement (#37). Without one of mine there is nothing to find (ADR 0005).</summary>
internal sealed class EditModel(ChalkerDbContext db, SkillCatalogue catalogue, Clock clock, TimeProvider time) : PageModel
{
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    public Skill Skill { get; private set; } = null!;

    public IReadOnlyList<SkillAchievementError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public AchievementForm Form => new(Date, Note, Today, Errors);

    public async Task<IActionResult> OnGetAsync(string key)
    {
        if (await Find(key) is not { } achievement)
        {
            return NotFound();
        }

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
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        return await db.SkillAchievements.SingleOrDefaultAsync(a => a.SkillKey == key);
    }
}
