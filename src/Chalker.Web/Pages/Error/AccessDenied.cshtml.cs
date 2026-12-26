using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Error;

/// <summary>
/// Shown to a signed-in user outside the Chalker group (#19). Public, fixed text, no data;
/// its only action is signing out.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[AlwaysOpen]
internal sealed class AccessDeniedModel : PageModel
{
    public void OnGet() => Response.StatusCode = StatusCodes.Status403Forbidden;

    public void OnPost() => OnGet();
}
