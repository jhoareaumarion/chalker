using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>A row of the settings menu.</summary>
internal sealed record SettingsRow(string Url, string Title, string Values);

/// <summary>The profile: the menu of the settings pages, with the current value of each (#363).</summary>
internal sealed class IndexModel(ChalkerDbContext db, Clock clock, ChalkerSettings settings, SkillCatalogue skills) : SettingsPageModel(db)
{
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

        Reset = new(await ResetCounts.Of(Db, skills), Refused: false);
        DisplayName = athlete.DisplayName;
        JoinedAt = await clock.ToLocal(athlete.JoinedAt);
        Zone = (await clock.Zone()).Id;
        (BoxCm, DumbbellKg, KettlebellKg) = (athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg);
        (Countdown, Bar, PartRest) = (athlete.CountdownSeconds, athlete.BarKg, athlete.PartRestSeconds);
        Sex = athlete.Sex;
        WeeklyTarget = athlete.WeeklyTarget;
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
