using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Types or corrects the duration of one of my done sessions (#906, ADR 0061 section 3): the wheel of M31 on a short page
/// of its own, mockup seance-duree-roue.html. What is saved is a typed duration, which a run or a watch never overwrites.
/// A plan has no duration, and another athlete's session is not found (ADR 0005).
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class DurationModel(ChalkerDbContext db, Clock clock, TimeProvider time, IStringLocalizer<Resources.Common> common, PartText text) : PageModel
{
    public const int Least = 1;

    public const int Most = 240;

    /// <summary>The usual durations, in one tap above the wheel (forms.md).</summary>
    public static readonly IReadOnlyList<int> Usual = [30, 45, 60, 75, 90];

    public static string PageUrl(Guid id) => $"/sessions/{id}/duration";

    public Session Session { get; private set; } = null!;

    /// <summary>« Noter l'effort », where the page comes from and goes back to.</summary>
    public string BackUrl => $"/sessions/{Session.Id}/rpe";

    /// <summary>What the session has today, and where it comes from.</summary>
    public DurationCard Card { get; private set; } = null!;

    /// <summary>The start and the end of the linked workout, when the duration comes from it.</summary>
    public (DateTime Start, DateTime End)? WatchTimes { get; private set; }

    /// <summary>The minutes the wheel opens on: the duration that counts, 60 without one.</summary>
    [BindProperty]
    public string? Minutes { get; set; }

    [BindProperty]
    public string? Version { get; set; }

    public string? Error { get; private set; }

    public string? Conflict { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        Minutes = (Card.Minutes is { } minutes ? Math.Clamp(minutes, Least, Most) : 60).ToString(CultureInfo.InvariantCulture);
        Version = EntryVersion.Of(Session.UpdatedAt);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        if (EntryVersion.Changed(Version, Session.UpdatedAt))
        {
            (Conflict, Version) = (common["Conflict.Saved", SessionSummary.Of(Session, common, text)], EntryVersion.Of(Session.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
        }

        if (!int.TryParse(Minutes?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < Least or > Most)
        {
            Error = "Duration.Error";
            return Page();
        }

        Session.TypeDuration(minutes * 60, time.GetUtcNow());
        await db.SaveChangesAsync();
        return Redirect(BackUrl);
    }

    private async Task<bool> Find(Guid id)
    {
        var session = await db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id && !s.IsPlanned);
        if (session is null)
        {
            return false;
        }

        Session = session;
        var watch = (await db.LinkedWorkouts([session.Id])).GetValueOrDefault(session.Id);
        Card = new(SessionLoad.Counted(session.DurationSeconds, session.DurationSource, watch?.DurationSeconds), watch?.DurationSeconds, null, watch is null ? null : ConnectedWatches.Source(watch.Provider, watch.Device));
        if (Card.Counted?.Origin == DurationOrigin.Watch && watch is not null)
        {
            var zone = await clock.Zone();
            WatchTimes = (TimeZoneInfo.ConvertTime(watch.StartsAt, zone).DateTime, TimeZoneInfo.ConvertTime(watch.EndsAt, zone).DateTime);
        }

        return true;
    }
}
