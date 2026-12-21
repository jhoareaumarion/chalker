using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// « Déconnecter Withings » (#832, ADR 0058): after the question, deletes the athlete's Withings data and tokens in
/// Open Wearables and forgets the connection. The user stays, and so does everything Chalker received. If Open
/// Wearables does not answer, nothing changes and the question comes back with an error.
/// </summary>
internal sealed class WithingsDisconnectModel(ChalkerDbContext db, ChalkerSettings settings, OpenWearables wearables, ILogger<WithingsDisconnectModel> logger)
    : SettingsPageModel(db)
{
    public bool Failed { get; private set; }

    public IActionResult OnGet() => settings.Wearables is null ? NotFound() : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.Wearables is null || await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        if (athlete.WearablesUserId is { } user && !await wearables.DeleteWithingsData(user, HttpContext.RequestAborted))
        {
            Failed = true;
            return Page();
        }

        athlete.WithingsDisconnected();
        await Db.SaveChangesAsync();
        logger.LogInformation("Athlete {AthleteId} disconnected Withings", athlete.Id);
        return Redirect("/profile?withings=disconnected");
    }
}
