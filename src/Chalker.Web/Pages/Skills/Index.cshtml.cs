using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Resources;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>The skill list (#29): what is within reach, then every family with my states.</summary>
internal sealed class IndexModel(ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text, IStringLocalizer<Common> common) : PageModel
{
    public sealed record FamilyRows(string Key, IReadOnlyList<SkillRow> Rows);

    public IReadOnlyList<SkillRow> ToDo { get; private set; } = [];

    public IReadOnlyList<FamilyRows> Families { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var mine = await db.SkillAchievements.ToDictionaryAsync(a => a.SkillKey, a => a.AchievedOn);
        var achieved = mine.Keys.ToHashSet(StringComparer.Ordinal);

        ToDo =
        [
            .. catalogue.All
                .Where(s => SkillCatalogue.StateOf(s, achieved) == SkillState.Available)
                .Select(s => new SkillRow(s, SkillState.Available, text[$"Family.{s.Family}"], ShowState: false)),
        ];
        Families =
        [
            .. catalogue.Families.Select(f => new FamilyRows(f.Key,
            [
                .. f.Skills.Select(s => new SkillRow(s, SkillCatalogue.StateOf(s, achieved), Since(s.Key), ShowState: false)),
            ])),
        ];

        string? Since(string key) => mine.TryGetValue(key, out var date)
            ? text["Since", date.ToString(common["Date.Short"], CultureInfo.CurrentCulture)].Value
            : null;
    }
}
