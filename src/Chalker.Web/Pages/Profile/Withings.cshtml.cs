using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The page « Withings » (#832): the state of the connection, its last sync, and « Déconnecter Withings »; when the
/// access is lost, « Reconnecter Withings » too. Not connected, it leads to « Connecter Withings ».
/// </summary>
internal sealed class WithingsModel(ChalkerDbContext db, ChalkerSettings settings, Clock clock, WithingsAccount account) : SettingsPageModel(db)
{
    public WithingsState State { get; private set; } = null!;

    /// <summary>The last sync of Open Wearables in the athlete's time zone; null before the first one, or when it does not answer.</summary>
    public DateTimeOffset? SyncedAt { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (settings.Wearables is null || await Load(tracked: false) is not { } athlete)
        {
            return NotFound();
        }

        State = await account.State(athlete, HttpContext.RequestAborted);
        if (!State.Connected && State.Status != WithingsStatus.Lost)
        {
            return Redirect("/profile/withings/connect");
        }

        SyncedAt = State.LastSyncedAt is { } synced ? await clock.ToLocal(synced) : null;
        return Page();
    }
}
