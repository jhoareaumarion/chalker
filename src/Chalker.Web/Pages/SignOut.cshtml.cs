using Chalker.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>
/// Sign-out (#20): a POST with an antiforgery token. Deletes the session row and the cookie, then
/// sends the browser to Keycloak's end-session endpoint (with id_token_hint), which ends the Keycloak
/// session and returns to "/". Open to non-members too, so the 403 page can sign out.
/// </summary>
[Authorize(Policy = Authentication.SignedInPolicy)]
internal sealed class SignOutModel(ILogger<SignOutModel> logger) : PageModel
{
    public IActionResult OnGet() => Redirect("/");

    public IActionResult OnPost()
    {
        logger.LogInformation("Signed out");
        return SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);
    }
}
