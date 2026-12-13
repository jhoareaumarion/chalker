using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Npgsql;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// One skill: my state, what comes before it and what it leads to (#29), and marking it as achieved (#37).
/// A locked skill takes a second post, from the confirmation this page renders.
/// </summary>
internal sealed class SkillModel(
    ChalkerDbContext db, SkillCatalogue catalogue, Clock clock, TimeProvider time, IStringLocalizer<Resources.Skills> text, IStringLocalizer<Common> common) : PageModel
{
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    [BindProperty]
    public bool Confirmed { get; set; }

    public Skill Skill { get; private set; } = null!;

    public SkillState State { get; private set; }

    public SkillAchievement? Achievement { get; private set; }

    public IReadOnlyList<SkillRow> Requires { get; private set; } = [];

    public IReadOnlyList<SkillRow> LeadsTo { get; private set; } = [];

    /// <summary>The prerequisites I have not achieved.</summary>
    public IReadOnlyList<Skill> Missing { get; private set; } = [];

    /// <summary>After marking: what became available.</summary>
    public IReadOnlyList<Skill> Unlocked { get; private set; } = [];

    public bool JustMarked { get; private set; }

    public bool Confirming { get; private set; }

    public IReadOnlyList<SkillAchievementError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public AchievementForm Form => new(Date, Note, Today, Errors);

    public async Task<IActionResult> OnGetAsync(string key, bool marked)
    {
        if (!await Load(key))
        {
            return NotFound();
        }

        Date = Today;
        JustMarked = marked && Achievement is not null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string key)
    {
        if (!await Load(key))
        {
            return NotFound();
        }

        // Already achieved: a double tap or a stale page; the skill page shows what is saved.
        if (Achievement is not null)
        {
            return Redirect($"/skills/{key}");
        }

        var (input, errors) = SkillAchievementInput.Validate(Date, Note, Today);
        if (input is null)
        {
            Errors = errors;
            return Page();
        }

        if (Missing.Count > 0 && !Confirmed)
        {
            Note = input.Note;
            Confirming = true;
            return Page();
        }

        db.SkillAchievements.Add(SkillAchievement.Create(key, input, time.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Redirect($"/skills/{key}");
        }

        return Redirect($"/skills/{key}?marked=true");
    }

    private async Task<bool> Load(string key)
    {
        if (catalogue.Find(key) is not { } skill)
        {
            return false;
        }

        var mine = await db.SkillAchievements.ToDictionaryAsync(a => a.SkillKey);
        var achieved = mine.Keys.ToHashSet(StringComparer.Ordinal);
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        Skill = skill;
        State = SkillCatalogue.StateOf(skill, achieved);
        Achievement = mine.GetValueOrDefault(key);
        Missing = [.. skill.Requires.Where(k => !achieved.Contains(k)).Select(catalogue.Get)];
        Requires = [.. skill.Requires.Select(k => Row(catalogue.Get(k)))];
        LeadsTo = [.. catalogue.LeadsTo(key).Select(Row)];
        Unlocked = [.. catalogue.LeadsTo(key).Where(s => SkillCatalogue.StateOf(s, achieved) == SkillState.Available)];
        return true;

        SkillRow Row(Skill other) => new(
            other,
            SkillCatalogue.StateOf(other, achieved),
            mine.TryGetValue(other.Key, out var a) ? text["Since", a.AchievedOn.ToString(common["Date.Short"], CultureInfo.CurrentCulture)].Value : null,
            ShowState: true);
    }
}
