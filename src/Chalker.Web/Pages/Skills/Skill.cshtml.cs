using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>One skill (#29): my state, what comes before it and what it leads to.</summary>
internal sealed class SkillModel(ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text, IStringLocalizer<Common> common) : PageModel
{
    public Skill Skill { get; private set; } = null!;

    public SkillState State { get; private set; }

    public IReadOnlyList<SkillRow> Requires { get; private set; } = [];

    public IReadOnlyList<SkillRow> LeadsTo { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(string key)
    {
        if (catalogue.Find(key) is not { } skill)
        {
            return NotFound();
        }

        var mine = await db.SkillAchievements.ToDictionaryAsync(a => a.SkillKey, a => a.AchievedOn);
        var achieved = mine.Keys.ToHashSet(StringComparer.Ordinal);
        Skill = skill;
        State = SkillCatalogue.StateOf(skill, achieved);
        Requires = [.. skill.Requires.Select(k => Row(catalogue.Get(k)))];
        LeadsTo = [.. catalogue.LeadsTo(key).Select(Row)];
        return Page();

        SkillRow Row(Skill other) => new(
            other,
            SkillCatalogue.StateOf(other, achieved),
            mine.TryGetValue(other.Key, out var date) ? text["Since", date.ToString(common["Date.Short"], CultureInfo.CurrentCulture)].Value : null,
            ShowState: true);
    }
}
