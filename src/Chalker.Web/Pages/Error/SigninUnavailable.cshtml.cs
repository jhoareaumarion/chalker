using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Error;

/// <summary>Shown when Keycloak cannot be reached. Public, fixed text.</summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[AlwaysOpen]
internal sealed class SigninUnavailableModel : PageModel
{
    public void OnGet() => Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
}
