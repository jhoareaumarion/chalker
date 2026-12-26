using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The page of a connected watch, Polar or Garmin (#904, #948, ADR 0062 section 6: one screen for every watch): the state
/// of the connection, what the athlete did not let it send, and the heart rate sensor of its workouts. A form, so it works
/// without script. Reached from the watch's row of Profil; only for an athlete who has it connected (or lost), and only
/// when it is offered.
/// </summary>
[Changes]
internal sealed class WatchModel(ChalkerDbContext db, ChalkerSettings settings, WearablesAccount account, Clock clock) : SettingsPageModel(db)
{
    /// <summary>What the radio buttons send: <c>auto</c> (what the watch says, or nothing), <c>chest</c> or <c>wrist</c>.</summary>
    public const string Auto = "auto";

    [FromRoute(Name = "app")]
    public string? AppKey { get; set; }

    [BindProperty(Name = "Sensor")]
    public string? Choice { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool Saved { get; set; }

    public WearableApp App => State.App;

    public ConnectionState State { get; private set; } = null!;

    /// <summary>The last synchronisation in the athlete's zone.</summary>
    public DateTimeOffset? SyncedAt { get; private set; }

    /// <summary>The sensor shown as chosen: <see cref="Auto"/>, <see cref="Workout.Chest"/> or <see cref="Workout.Wrist"/>.</summary>
    public string Sensor { get; private set; } = Auto;

    public async Task<IActionResult> OnGetAsync()
    {
        if (settings.Wearables?.Find(AppKey) is not { } app || await Load(tracked: false) is not { } athlete)
        {
            return NotFound();
        }

        if (!await Read(app, athlete))
        {
            return Redirect("/profile");
        }

        Sensor = app.SensorOf(athlete) ?? Auto;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.Wearables?.Find(AppKey) is not { } app || await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        if (!await Read(app, athlete))
        {
            return Redirect("/profile");
        }

        if (!(Choice is Auto or Workout.Chest or Workout.Wrist) || !app.ChooseSensor(athlete, Choice == Auto ? null : Choice))
        {
            return BadRequest();
        }

        await Db.SaveChangesAsync();
        return Redirect(app.SettingsPath + "?saved=true");
    }

    /// <summary>Reads the connection state; false when the watch is not one of the athlete's apps.</summary>
    private async Task<bool> Read(WearableApp app, Athlete athlete)
    {
        State = (await account.States(athlete, HttpContext.RequestAborted)).Single(s => s.App == app);
        SyncedAt = State.LastSyncedAt is { } at ? await clock.ToLocal(at) : null;
        return State.Listed;
    }
}
