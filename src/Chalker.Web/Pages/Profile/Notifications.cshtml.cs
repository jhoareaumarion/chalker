using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Profile;

/// <summary>Notifications on this device (ADR 0027). Absent when they are not set up.</summary>
[Changes]
internal sealed class NotificationsModel(ChalkerDbContext db, ChalkerSettings settings, TimeProvider time) : PageModel
{
    /// <summary>The public VAPID key a device subscribes with.</summary>
    public string PublicKey => settings.Push!.PublicKey;

    /// <summary>The addresses of the athlete's subscribed devices: the script looks for this one among them.</summary>
    public IReadOnlyList<string> PushEndpoints { get; private set; } = [];

    /// <summary>What became of the test notification just sent.</summary>
    [BindProperty(SupportsGet = true)]
    public PushOutcome? Tested { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (settings.Push is null)
        {
            return NotFound();
        }

        PushEndpoints = await db.PushSubscriptions.Select(s => s.Endpoint).ToListAsync();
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
}
