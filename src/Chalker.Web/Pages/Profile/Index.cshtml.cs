using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Profile;

/// <summary>A row of the settings menu.</summary>
internal sealed record SettingsRow(string Url, string Title, string Values);

/// <summary>The profile: the menu of the settings pages, with the current value of each (#363).</summary>
internal sealed class IndexModel(ChalkerDbContext db, Clock clock, ChalkerSettings settings, SkillCatalogue skills, WearablesAccount wearables, SiteState site) : SettingsPageModel(db)
{
    /// <summary>
    /// The state of each app of Open Wearables (#832, #862), with its last sync in the athlete's time zone; empty when
    /// Open Wearables is not configured, and then nothing names an app.
    /// </summary>
    public IReadOnlyList<(ConnectionState State, DateTimeOffset? SyncedAt)> Apps { get; private set; } = [];

    /// <summary>Today in the athlete's zone: the state line of an app says « à 18:59 » or « hier ».</summary>
    public DateOnly Today { get; private set; }

    /// <summary>
    /// The short state line of an app's row (#904), the same width at 320 px: « Synchro à 18:59 » today, « Synchro hier »,
    /// « Synchro 18 déc. » before, « Synchro à venir » before the first one.
    /// </summary>
    public string SyncLine(DateTimeOffset? syncedAt, IStringLocalizer text, System.Globalization.CultureInfo culture) => syncedAt switch
    {
        null => text["Row.Waiting"].Value,
        { } at when DateOnly.FromDateTime(at.DateTime) == Today => text["Row.Synced.Today", at.ToString("HH:mm", culture)].Value,
        { } at when DateOnly.FromDateTime(at.DateTime) == Today.AddDays(-1) => text["Row.Synced.Yesterday"].Value,
        { } at => text["Row.Synced.Date", at.ToString("d MMM", culture)].Value,
    };

    /// <summary>The apps Profil lists: connected, or whose access was lost.</summary>
    public IEnumerable<(ConnectionState State, DateTimeOffset? SyncedAt)> Listed => Apps.Where(a => a.State.Listed);

    /// <summary>
    /// The messages about the apps, from the state Open Wearables gives rather than from the address alone (#832): a
    /// return that says connected shows nothing unless it is, and a failure that ended connected says connected. How
    /// the way back, or « Déconnecter », ended is in <c>?withings=</c>, <c>?polar=</c> or <c>?garmin=</c>: connected, refused, failed or
    /// disconnected.
    /// </summary>
    public IEnumerable<(string Key, string Kind)> AppMessages => Apps
        .Select(a => Message(a.State.App.Name, Request.Query[a.State.App.Key].ToString(), a.State.Connected, a.State.Missing != MissingAccess.None))
        .OfType<(string, string)>();

    private static (string Key, string Kind)? Message(string app, string outcome, bool connected, bool partial) => (outcome, connected) switch
    {
        ("connected" or "refused" or "failed", true) when partial => (app + ".Partial", "info"),
        ("connected" or "refused" or "failed", true) => (app + ".Connected", "success"),
        ("refused", false) => (app + ".Refused", "info"),
        ("failed", false) => (app + ".Failed", "error"),
        ("disconnected", false) => (app + ".Disconnected", "success"),
        _ => null,
    };

    public string Version { get; } = AppVersion.Current;

    public bool CanReportBugs => settings.BugReport is not null;

    /// <summary>The public VAPID key a device subscribes with; null when notifications are not set up.</summary>
    public string? PushPublicKey => settings.Push?.PublicKey;

    /// <summary>The addresses of the athlete's subscribed devices: the script looks for this one among them.</summary>
    public IReadOnlyList<string> PushEndpoints { get; private set; } = [];

    /// <summary>The question of the reset dialog, with the athlete's counts (#554).</summary>
    public ResetQuestion Reset { get; private set; } = null!;

    public string DisplayName { get; private set; } = "";

    public DateTimeOffset JoinedAt { get; private set; }

    public string Zone { get; private set; } = "";

    public decimal BoxCm { get; private set; }

    public decimal DumbbellKg { get; private set; }

    public decimal KettlebellKg { get; private set; }

    public short Countdown { get; private set; }

    public short Bar { get; private set; }

    public short PartRest { get; private set; }

    public Sex? Sex { get; private set; }

    public short? WeeklyTarget { get; private set; }

    public short? HeightCm { get; private set; }

    /// <summary>The latest weight (#828), typed or received (#833); null when there is none.</summary>
    public BodyWeight? LastWeight { get; private set; }

    /// <summary>The latest weigh-in that brought a body composition (#833); null when none did, and the row is not shown.</summary>
    public BodyWeight? Composition { get; private set; }

    /// <summary>Which settings page has just saved, if one has.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Saved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool CountdownSaved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool ZoneSaved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool TargetSaved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool SexSaved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool HeightSaved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool HeightRemoved { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool WeightDeleted { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        if (settings.Push is not null)
        {
            PushEndpoints = await Db.PushSubscriptions.Select(s => s.Endpoint).ToListAsync();
        }

        if (settings.Wearables is not null && !site.Switched)
        {
            var apps = new List<(ConnectionState, DateTimeOffset?)>();
            foreach (var state in await wearables.States(athlete, HttpContext.RequestAborted))
            {
                apps.Add((state, state.LastSyncedAt is { } synced ? await clock.ToLocal(synced) : null));
            }

            Apps = apps;
            Today = await clock.Today();
        }

        Reset = new(await ResetCounts.Of(Db, skills), Refused: false, Wearables: settings.Wearables is not null && athlete.WearablesUserId is not null);
        DisplayName = athlete.DisplayName;
        JoinedAt = await clock.ToLocal(athlete.JoinedAt);
        Zone = (await clock.Zone()).Id;
        (BoxCm, DumbbellKg, KettlebellKg) = (athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg);
        (Countdown, Bar, PartRest) = (athlete.CountdownSeconds, athlete.BarKg, athlete.PartRestSeconds);
        Sex = athlete.Sex;
        WeeklyTarget = athlete.WeeklyTarget;
        HeightCm = athlete.HeightCm;
        LastWeight = await WeightsModel.NewestFirst(Db.BodyWeights.AsNoTracking()).FirstOrDefaultAsync();
        Composition = await CompositionModel.Latest(Db).FirstOrDefaultAsync();
        return Page();
    }

    /// <summary>« Sexe » (#707): <c>men</c> or <c>women</c>, nothing else. Saved on change by the script; there is no button.</summary>
    public async Task<IActionResult> OnPostSexAsync([FromForm(Name = "Sex")] string? sex)
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (!SexKey.TryParse(sex, out var chosen))
        {
            return BadRequest();
        }

        athlete.ChooseSex(chosen);
        await Db.SaveChangesAsync();
        return RedirectToPage("Index", new { sexSaved = true });
    }
}
