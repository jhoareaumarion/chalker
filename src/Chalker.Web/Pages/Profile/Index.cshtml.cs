using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Profile;

internal sealed class IndexModel(ChalkerDbContext db, Clock clock, ChalkerSettings settings, TimeProvider time) : PageModel
{
    public string Version { get; } = AppVersion.Current;

    public bool CanReportBugs => settings.BugReport is not null;

    /// <summary>The public VAPID key a device subscribes with; null when notifications are not set up.</summary>
    public string? PushPublicKey => settings.Push?.PublicKey;

    /// <summary>The addresses of the athlete's subscribed devices: the script looks for this one among them.</summary>
    public IReadOnlyList<string> PushEndpoints { get; private set; } = [];

    /// <summary>What became of the test notification just sent.</summary>
    [BindProperty(SupportsGet = true)]
    public PushOutcome? Tested { get; set; }

    public string DisplayName { get; private set; } = "";

    public DateTimeOffset JoinedAt { get; private set; }

    /// <summary>The zones the athlete can choose (#124), by identifier.</summary>
    public IReadOnlyList<string> Zones { get; private set; } = [];

    /// <summary>The athlete's zone, as the select sends it.</summary>
    [BindProperty]
    public string? Zone { get; set; }

    /// <summary>Whether the zone was just saved.</summary>
    [BindProperty(SupportsGet = true)]
    public bool ZoneSaved { get; set; }

    /// <summary>Whether the zone sent is not one of the list.</summary>
    public bool ZoneRefused { get; private set; }

    /// <summary>The default box height, dumbbell and kettlebell (#98), as the radio buttons send them.</summary>
    [BindProperty]
    public string? Box { get; set; }

    [BindProperty]
    public string? Dumbbell { get; set; }

    [BindProperty]
    public string? Kettlebell { get; set; }

    /// <summary>The get-ready countdown of a run (#267), as the radio buttons send it.</summary>
    [BindProperty]
    public short Countdown { get; set; }

    /// <summary>The athlete's bar (#333), as the radio buttons send it; absent leaves it.</summary>
    [BindProperty]
    public short? Bar { get; set; }

    /// <summary>The rest between two parts of a run (#332), in seconds.</summary>
    [BindProperty]
    public short PartRest { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool CountdownSaved { get; set; }

    /// <summary>Whether the defaults were just saved.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Saved { get; set; }

    /// <summary>Whether a value sent was not a standard one.</summary>
    public bool Refused { get; private set; }

    public decimal BoxCm { get; private set; }

    public decimal DumbbellKg { get; private set; }

    public decimal KettlebellKg { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        await Show(athlete);
        return Page();
    }

    /// <summary>Turns notifications on for the device that posts (#215).</summary>
    public async Task<IActionResult> OnPostSubscribeAsync(string? endpoint, string? p256dh, string? auth, string? replaces)
    {
        if (settings.Push is null)
        {
            return NotFound();
        }

        if (DeviceSubscription.Create(endpoint, p256dh, auth, time.GetUtcNow()) is not { } subscription)
        {
            return BadRequest();
        }

        // The browser dropped its previous subscription before making this one.
        await db.PushSubscriptions.Where(s => s.Endpoint == replaces).ExecuteDeleteAsync();
        if (await db.PushSubscriptions.SingleOrDefaultAsync(s => s.Endpoint == subscription.Endpoint) is { } known)
        {
            known.Renew(subscription);
        }
        else
        {
            db.PushSubscriptions.Add(subscription);
        }

        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    /// <summary>Turns notifications off for the device that posts (#215).</summary>
    public async Task<IActionResult> OnPostUnsubscribeAsync(string? endpoint)
    {
        await db.PushSubscriptions.Where(s => s.Endpoint == endpoint).ExecuteDeleteAsync();
        return RedirectToPage();
    }

    /// <summary>Sends a test notification to every device of the athlete (#216).</summary>
    public async Task<IActionResult> OnPostTestAsync([FromServices] PushSender sender, [FromServices] IStringLocalizer<Resources.Profile> text)
    {
        if (settings.Push is null)
        {
            return NotFound();
        }

        var devices = await db.PushSubscriptions.ToListAsync();
        var notification = new Notification(text["Push.Test.Title"], text["Push.Test.Body"], "/profile");
        var outcomes = await Task.WhenAll(devices.Select(d => sender.Send(d, notification, HttpContext.RequestAborted)));
        db.PushSubscriptions.RemoveRange(devices.Where((_, i) => outcomes[i] == PushOutcome.Gone));
        await db.SaveChangesAsync();

        // The worst news first; with no device left at all, the athlete is told to turn notifications on again.
        var tested = outcomes.Contains(PushOutcome.Failed) ? PushOutcome.Failed
            : outcomes.Contains(PushOutcome.Sent) ? PushOutcome.Sent
            : PushOutcome.Gone;
        return RedirectToPage(new { tested });
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (Parse(Box) is { } box && Parse(Dumbbell) is { } dumbbell && Parse(Kettlebell) is { } kettlebell && athlete.ChooseDefaults(box, dumbbell, kettlebell))
        {
            await db.SaveChangesAsync();
            return RedirectToPage(new { saved = true });
        }

        Refused = true;
        await Show(athlete);
        return Page();
    }

    public async Task<IActionResult> OnPostRunAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (!athlete.ChooseCountdown(Countdown) || !athlete.ChoosePartRest(PartRest) || (Bar is { } bar && !athlete.ChooseBar(bar)))
        {
            return BadRequest();
        }

        await db.SaveChangesAsync();
        return RedirectToPage(new { countdownSaved = true });
    }

    public async Task<IActionResult> OnPostTimeZoneAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (Zone is not null && AllZones().Contains(Zone))
        {
            athlete.ChooseTimeZone(Zone);
            await db.SaveChangesAsync();
            return RedirectToPage(new { zoneSaved = true });
        }

        ZoneRefused = true;
        await Show(athlete);
        return Page();
    }

    // The system's list has America/Montreal only as America/Toronto; #124 asks for it by name.
    private IReadOnlyList<string> AllZones() =>
    [
        .. TimeZoneInfo.GetSystemTimeZones().Select(z => z.Id)
            .Append("America/Montreal")
            .Append(settings.TimeZone.Id)
            .Distinct()
            .Order(StringComparer.Ordinal),
    ];

    private async Task<Athlete?> Load(bool tracked)
    {
        var id = User.AthleteId();
        var athletes = tracked ? db.Athletes : db.Athletes.AsNoTracking();
        return id is null ? null : await athletes.SingleOrDefaultAsync(a => a.Id == id);
    }

    private async Task Show(Athlete athlete)
    {
        if (settings.Push is not null)
        {
            PushEndpoints = await db.PushSubscriptions.Select(s => s.Endpoint).ToListAsync();
        }

        DisplayName = athlete.DisplayName;
        JoinedAt = await clock.ToLocal(athlete.JoinedAt);
        Zones = AllZones();
        Zone = (await clock.Zone()).Id;
        (BoxCm, DumbbellKg, KettlebellKg) = (athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg);
        Countdown = athlete.CountdownSeconds;
        Bar = athlete.BarKg;
        PartRest = athlete.PartRestSeconds;
    }

    private static decimal? Parse(string? text) =>
        decimal.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
}
