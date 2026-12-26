using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>
/// Sign-out (#20): a POST with an antiforgery token. Deletes the session row and the cookie, then
/// sends the browser to Keycloak's end-session endpoint (with id_token_hint), which ends the Keycloak
/// session and returns to "/". Open to non-members too, so the 403 page can sign out.
/// </summary>
[Authorize(Policy = Authentication.SignedInPolicy)]
[AlwaysOpen]
internal sealed class SignOutModel(ChalkerDbContext db, ILogger<SignOutModel> logger) : PageModel
{
    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync(string? pushEndpoint)
    {
        // The script names the device's subscription: it stops with the sign-in (ADR 0027).
        if (pushEndpoint is not null)
        {
            await db.PushSubscriptions.Where(s => s.Endpoint == pushEndpoint).ExecuteDeleteAsync();
        }

        // Erases everything the browser keeps for Chalker: the copies of pages and the service worker (#192).
        Response.Headers["Clear-Site-Data"] = "\"storage\"";
        logger.LogInformation("Signed out");
        return SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);
    }
}
