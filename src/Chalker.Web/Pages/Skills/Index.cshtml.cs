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
    public sealed record FamilyRows(string Key, IReadOnlyList<SkillRow> Rows)
    {
        public int Achieved => Rows.Count(r => r.State == SkillState.Achieved);
    }

    /// <summary>How many of the latest achievements the page lists (#42).</summary>
    private const int Latest = 5;

    public int Total => Families.Sum(f => f.Rows.Count);

    public int Achieved => Families.Sum(f => f.Achieved);

    /// <summary>My latest achievements, newest first, each with its date.</summary>
    public IReadOnlyList<(Skill Skill, DateOnly On)> Recent { get; private set; } = [];

    public IReadOnlyList<SkillRow> ToDo { get; private set; } = [];

    public IReadOnlyList<FamilyRows> Families { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var saved = await db.SkillAchievements.OrderByDescending(a => a.AchievedOn).ThenByDescending(a => a.CreatedAt).ToListAsync();
        var mine = saved.ToDictionary(a => a.SkillKey, a => a.AchievedOn);
        // A skill no longer in the tree is not shown (#29).
        Recent = [.. saved.Where(a => catalogue.Find(a.SkillKey) is not null).Take(Latest).Select(a => (catalogue.Get(a.SkillKey), a.AchievedOn))];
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
