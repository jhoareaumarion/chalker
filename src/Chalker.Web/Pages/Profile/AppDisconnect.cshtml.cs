using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// « Déconnecter Withings », Polar or Garmin (#832, #862, #948, ADR 0058): after the question, deletes the athlete's
/// data and tokens of that app in Open Wearables and forgets the connection. The user stays, with the other apps, and
/// so does everything Chalker received. If Open Wearables does not answer, nothing changes and the question comes back
/// with an error.
/// </summary>
[Changes(SiteChange.OwnData)]
internal sealed class AppDisconnectModel(ChalkerDbContext db, ChalkerSettings settings, OpenWearables wearables, ILogger<AppDisconnectModel> logger)
    : SettingsPageModel(db)
{
    [FromRoute(Name = "app")]
    public string? AppKey { get; set; }

    public WearableApp App { get; private set; } = null!;

    public bool Failed { get; private set; }

    public IActionResult OnGet()
    {
        if (settings.Wearables?.Find(AppKey) is not { } app)
        {
            return NotFound();
        }

        App = app;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.Wearables?.Find(AppKey) is not { } app || await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        App = app;
        if (athlete.WearablesUserId is { } user && !await wearables.DeleteData(app, user, HttpContext.RequestAborted))
        {
            Failed = true;
            return Page();
        }

        app.Disconnected(athlete);
        await Db.SaveChangesAsync();
        logger.LogInformation("Athlete {AthleteId} disconnected {App}", athlete.Id, app.Name);
        return Redirect($"/profile?{app.Key}=disconnected");
    }
}
