using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// Polar's settings (#904, ADR 0061 section 3): the state of the connection and the heart rate sensor of the athlete's
/// Polar workouts. A form, so it works without script. Reached from the Polar row of Profil; only for an athlete who has
/// Polar connected (or lost), and only when Open Wearables is configured.
/// </summary>
internal sealed class PolarModel(ChalkerDbContext db, ChalkerSettings settings, WearablesAccount account, Clock clock) : SettingsPageModel(db)
{
    /// <summary>What the radio buttons send: <c>auto</c> (the inference, or nothing), <c>chest</c> or <c>wrist</c>.</summary>
    public const string Auto = "auto";

    [BindProperty(Name = "Sensor")]
    public string? Choice { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool Saved { get; set; }

    public ConnectionState State { get; private set; } = null!;

    /// <summary>The last synchronisation in the athlete's zone.</summary>
    public DateTimeOffset? SyncedAt { get; private set; }

    /// <summary>The sensor shown as chosen: <see cref="Auto"/>, <see cref="Workout.Chest"/> or <see cref="Workout.Wrist"/>.</summary>
    public string Sensor { get; private set; } = Auto;

    /// <summary>Whether « Déduire automatiquement » is offered (<see cref="PolarSensors.NoRrMeansWrist"/>).</summary>
    public static bool Infers => PolarSensors.NoRrMeansWrist;

    public async Task<IActionResult> OnGetAsync()
    {
        if (await Open() is not { } athlete)
        {
            return NotFound();
        }

        if (!await Read(athlete))
        {
            return Redirect("/profile");
        }

        Sensor = athlete.PolarSensor ?? Auto;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await Open(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        if (!await Read(athlete))
        {
            return Redirect("/profile");
        }

        if (!(Choice is Auto or Workout.Chest or Workout.Wrist) || !athlete.ChoosePolarSensor(Choice == Auto ? null : Choice))
        {
            return BadRequest();
        }

        await Db.SaveChangesAsync();
        return Redirect("/profile/polar?saved=true");
    }

    private async Task<Athlete?> Open(bool tracked = false) =>
        settings.Wearables is null ? null : await Load(tracked);

    /// <summary>Reads the connection state; false when Polar is not one of the athlete's apps.</summary>
    private async Task<bool> Read(Athlete athlete)
    {
        State = (await account.States(athlete, HttpContext.RequestAborted)).Single(s => s.App == WearableApp.Polar);
        SyncedAt = State.LastSyncedAt is { } at ? await clock.ToLocal(at) : null;
        return State.Listed;
    }
}
