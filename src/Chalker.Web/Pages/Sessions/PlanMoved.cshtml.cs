using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The old addresses of « Planifier une séance », <c>/sessions/plan/kind</c> and <c>/sessions/plan/wod</c>, lead to the
/// pages of « Nouvelle séance » that replace them (ADR 0052).
/// </summary>
[Changes]
internal sealed class PlanMovedModel : PageModel
{
    public IActionResult OnGet() => Redirect(Request.Path.Value!.EndsWith("wod", StringComparison.OrdinalIgnoreCase) ? ChoicePages.Wod : ChoicePages.Kind);
}
