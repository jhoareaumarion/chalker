using Chalker.Domain;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// What the suggestions rest on (#209): the evidence behind each skill's supporting movements (ADR 0026) and how the
/// muscle map is counted (ADR 0020). Read-only, from the catalogue in memory.
/// </summary>
internal sealed class EvidenceModel(SkillCatalogue catalogue) : PageModel
{
    public IReadOnlyList<Skillset> Skillsets => catalogue.Skillsets;
}
