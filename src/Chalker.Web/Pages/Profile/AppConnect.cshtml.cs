using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// « Connecter Withings » or « Connecter Polar » (#832, #862, ADR 0058): what Chalker will receive, then a POST that
/// asks Open Wearables for the consent page of the app and goes there. The state that comes back is kept in a
/// protected cookie of that app, with the athlete it was given to, for 15 minutes. « Reconnecter » posts here too.
/// </summary>
internal sealed class AppConnectModel(ChalkerDbContext db, ChalkerSettings settings, WearablesAccount account, OpenWearables wearables, IDataProtectionProvider protection)
    : SettingsPageModel(db)
{
    [FromRoute(Name = "app")]
    public string? AppKey { get; set; }

    public WearableApp App { get; private set; } = null!;

    /// <summary>Open Wearables did not give the consent address: the page says so, and nothing is stored but the user.</summary>
    public bool Failed { get; private set; }

    public IActionResult OnGet()
    {
        if (settings.Wearables is null || WearableApp.Find(AppKey) is not { } app)
        {
            return NotFound();
        }

        App = app;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.Wearables is null || WearableApp.Find(AppKey) is not { } app || await Load(tracked: false) is not { } athlete)
        {
            return NotFound();
        }

        App = app;
        var returnUrl = ReturnUrl(settings, app);
        if (await account.User(athlete, HttpContext.RequestAborted) is not { } user
            || await wearables.Authorize(app, user, returnUrl, HttpContext.RequestAborted) is not { } consent)
        {
            Failed = true;
            return Page();
        }

        ConsentCookie.Write(HttpContext, protection, app, athlete.Id, consent.State);
        return Redirect(consent.Url.AbsoluteUri);
    }

    /// <summary>Where the app comes back, through the gateway (ADR 0058): the same address for the request and the check.</summary>
    public static Uri ReturnUrl(ChalkerSettings settings, WearableApp app) => new(settings.PublicUrl.AbsoluteUri.TrimEnd('/') + app.ReturnPath);
}
