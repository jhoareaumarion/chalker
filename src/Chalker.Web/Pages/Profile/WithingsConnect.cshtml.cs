using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// « Connecter Withings » (#832, ADR 0058): what Chalker will receive, then a POST that asks Open Wearables for the
/// consent page of Withings and goes there. The state that comes back is kept in a protected cookie with the athlete
/// it was given to, for 15 minutes. « Reconnecter Withings » posts here too.
/// </summary>
internal sealed class WithingsConnectModel(ChalkerDbContext db, ChalkerSettings settings, WithingsAccount account, OpenWearables wearables, IDataProtectionProvider protection)
    : SettingsPageModel(db)
{
    public const string ReturnPath = "/profile/withings/return";

    /// <summary>Open Wearables did not give the consent address: the page says so, and nothing is stored but the user.</summary>
    public bool Failed { get; private set; }

    public IActionResult OnGet() => settings.Wearables is null ? NotFound() : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.Wearables is null || await Load(tracked: false) is not { } athlete)
        {
            return NotFound();
        }

        var returnUrl = ReturnUrl(settings);
        if (await account.User(athlete, HttpContext.RequestAborted) is not { } user
            || await wearables.Authorize(user, returnUrl, HttpContext.RequestAborted) is not { } consent)
        {
            Failed = true;
            return Page();
        }

        WithingsConsentCookie.Write(HttpContext, protection, athlete.Id, consent.State);
        return Redirect(consent.Url.AbsoluteUri);
    }

    /// <summary>Where Withings comes back, through the gateway (ADR 0058): the same address for the request and the check.</summary>
    public static Uri ReturnUrl(ChalkerSettings settings) => new(settings.PublicUrl.AbsoluteUri.TrimEnd('/') + ReturnPath);
}
