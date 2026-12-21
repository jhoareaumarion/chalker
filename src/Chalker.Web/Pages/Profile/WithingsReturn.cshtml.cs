using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The way back from Withings (#832, ADR 0058): the gateway redirects here what Withings sends to Open Wearables. A
/// refusal, or a state that is not the one given to the signed-in athlete, ends on Profil without a word to Open
/// Wearables; otherwise the code is handed over at once. Always ends on Profil, which reads the state itself. Neither
/// the code nor the state is ever logged: the request log keeps the route, not the query.
/// </summary>
internal sealed class WithingsReturnModel(ChalkerDbContext db, ChalkerSettings settings, OpenWearables wearables, IDataProtectionProvider protection, TimeProvider time, ILogger<WithingsReturnModel> logger)
    : SettingsPageModel(db)
{
    public async Task<IActionResult> OnGetAsync([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        if (settings.Wearables is null || await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        var matches = WithingsConsentCookie.Matches(HttpContext, protection, athlete.Id, state);
        if (!string.IsNullOrEmpty(error))
        {
            return Back("refused");
        }

        if (!matches || string.IsNullOrEmpty(code) || athlete.WearablesUserId is null)
        {
            logger.LogWarning("Withings return refused for athlete {AthleteId}: not the consent given to them", athlete.Id);
            return Back("failed");
        }

        if (!await wearables.HandOver(code, state!, WithingsConnectModel.ReturnUrl(settings), HttpContext.RequestAborted))
        {
            return Back("failed");
        }

        athlete.WithingsConnected(time.GetUtcNow());
        await Db.SaveChangesAsync();
        logger.LogInformation("Athlete {AthleteId} connected Withings", athlete.Id);
        return Back("connected");
    }

    private RedirectResult Back(string outcome) => Redirect("/profile?withings=" + outcome);
}
