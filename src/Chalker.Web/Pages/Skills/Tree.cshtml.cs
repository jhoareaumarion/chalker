using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>The skills, drawn as a tree (#41): one family at a time, or all of them for a wide screen (ADR 0023). Also served at /skills.</summary>
internal sealed class TreeModel(ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text) : PageModel
{
    /// <summary>The address of the drawing of every family.</summary>
    private const string Whole = "all";

    public sealed record FamilyLink(string Key, int Achieved, int Total);

    /// <summary>The family drawn; null for all of them.</summary>
    public string? Family { get; private set; }

    public IReadOnlyList<FamilyLink> Families { get; private set; } = [];

    public IHtmlContent Drawing { get; private set; } = HtmlString.Empty;

    public async Task<IActionResult> OnGetAsync(string? family)
    {
        var shown = family ?? catalogue.Families[0].Key;
        if (shown != Whole && catalogue.Families.All(f => f.Key != shown))
        {
            return NotFound();
        }

        var achieved = (await db.SkillAchievements.Select(a => a.SkillKey).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        var markup = new SkillTreeMarkup(catalogue, achieved, text);
        Family = shown == Whole ? null : shown;
        Families = [.. catalogue.Families.Select(f => new FamilyLink(f.Key, f.Skills.Count(s => achieved.Contains(s.Key)), f.Skills.Count))];
        Drawing = Family is null ? markup.All() : markup.Family(Family);
        return Page();
    }
}
