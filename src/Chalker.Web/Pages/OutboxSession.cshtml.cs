using Chalker.Web.Auth;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>
/// What the outbox needs before it sends: who is signed in, so that a change goes only as its author, and a
/// fresh antiforgery token, the one of the form having expired (#195).
/// </summary>
[AlwaysOpen]
internal sealed class OutboxSessionModel(IAntiforgery antiforgery) : PageModel
{
    public IActionResult OnGet() =>
        new JsonResult(new { athlete = User.AthleteId(), token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
}
