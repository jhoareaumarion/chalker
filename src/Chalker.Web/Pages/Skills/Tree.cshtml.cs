using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>The skills, drawn as a tree (#41): one skillset at a time, or all of them for a wide screen (ADR 0023). Also served at /skills.</summary>
internal sealed class TreeModel(ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text) : PageModel
{
    /// <summary>The address of the drawing of every skillset.</summary>
    private const string Whole = "all";

    public sealed record SkillsetLink(string Key, int Achieved, int Total, int Started);

    /// <summary>The skillset drawn; null for all of them.</summary>
    public string? Skillset { get; private set; }

    public IReadOnlyList<SkillsetLink> Skillsets { get; private set; } = [];

    public IHtmlContent Drawing { get; private set; } = HtmlString.Empty;

    public async Task<IActionResult> OnGetAsync(string? skillset)
    {
        var shown = skillset ?? catalogue.Skillsets[0].Key;
        if (shown != Whole && catalogue.Skillsets.All(f => f.Key != shown))
        {
            return NotFound();
        }

        var progress = await db.SkillProgress(catalogue);
        var markup = new SkillTreeMarkup(catalogue, progress, text);
        Skillset = shown == Whole ? null : shown;
        Skillsets = [.. catalogue.Skillsets.Select(f => new SkillsetLink(f.Key, f.Skills.Count(s => progress.Achieved.Contains(s.Key)), f.Skills.Count, f.Skills.Count(s => progress.Started.Contains(s.Key))))];
        Drawing = Skillset is null ? markup.All() : markup.Skillset(Skillset);
        return Page();
    }
}
