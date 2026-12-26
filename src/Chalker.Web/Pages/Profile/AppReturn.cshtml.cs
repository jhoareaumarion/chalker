using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The way back from Withings, Polar or Garmin (#832, #862, #948, ADR 0058): the gateway redirects here what the app sends to Open
/// Wearables. A refusal, or a state that is not the one given to the signed-in athlete for this app, ends on Profil
/// without a word to Open Wearables; otherwise the code is handed over at once. Always ends on Profil, which reads the
/// state itself. Neither the code nor the state is ever logged: the request log keeps the route, not the query.
/// </summary>
[Changes]
internal sealed class AppReturnModel(ChalkerDbContext db, ChalkerSettings settings, OpenWearables wearables, IDataProtectionProvider protection, TimeProvider time, ILogger<AppReturnModel> logger)
    : SettingsPageModel(db)
{
    public async Task<IActionResult> OnGetAsync([FromRoute(Name = "app")] string? key, [FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        if (settings.Wearables?.Find(key) is not { } app || await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        var matches = ConsentCookie.Matches(HttpContext, protection, app, athlete.Id, state);
        if (!string.IsNullOrEmpty(error))
        {
            return Back(app, "refused");
        }

        if (!matches || string.IsNullOrEmpty(code) || athlete.WearablesUserId is null)
        {
            logger.LogWarning("{App} return refused for athlete {AthleteId}: not the consent given to them", app.Name, athlete.Id);
            return Back(app, "failed");
        }

        if (!await wearables.HandOver(app, code, state!, AppConnectModel.ReturnUrl(settings, app), HttpContext.RequestAborted))
        {
            return Back(app, "failed");
        }

        app.Connected(athlete, time.GetUtcNow());
        await Db.SaveChangesAsync();
        logger.LogInformation("Athlete {AthleteId} connected {App}", athlete.Id, app.Name);
        return Back(app, "connected");
    }

    private RedirectResult Back(WearableApp app, string outcome) => Redirect($"/profile?{app.Key}={outcome}");
}
