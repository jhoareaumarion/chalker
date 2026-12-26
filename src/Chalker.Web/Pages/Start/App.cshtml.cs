using Chalker.Web.Auth;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// The first sign-in on Android (#1139): the app first, or the site. Nothing exists on the site yet. « Continuer sur le site »
/// signs in again, which Keycloak answers at once: that sign-in creates the athlete, after the same checks as any other.
/// </summary>
[Authorize(Policy = Authentication.SignedInPolicy)]
[AlwaysOpen]
internal sealed class AppModel(AndroidApp app) : PageModel
{
    public Uri? Play { get; private set; }

    public IActionResult OnGet()
    {
        Play = app.Url;
        return Newcomer && Play is not null ? Page() : Redirect("/");
    }

    public IActionResult OnPost()
    {
        if (!Newcomer)
        {
            return Redirect("/");
        }

        var properties = new AuthenticationProperties { RedirectUri = "/" };
        properties.Items[Authentication.OnTheSite] = "yes";
        return Challenge(properties, OpenIdConnectDefaults.AuthenticationScheme);
    }

    private bool Newcomer => User.HasClaim(c => c.Type == ChalkerClaims.Newcomer);
}
