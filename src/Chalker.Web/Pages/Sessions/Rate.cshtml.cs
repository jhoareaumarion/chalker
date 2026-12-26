using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Rates the effort of one of my done sessions, and nothing else (#391): the card of the list posts here. A plan, or
/// another athlete's session, is not found (ADR 0005).
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class RateModel(ChalkerDbContext db, TimeProvider time, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common, PartText text) : PageModel
{
    public Session Session { get; private set; } = null!;

    /// <summary>The session's page.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    [BindProperty]
    public int? Rpe { get; set; }

    /// <summary>« watch » when the athlete took the watch's duration, which drops the one typed (#906).</summary>
    [BindProperty]
    public string? Source { get; set; }

    /// <summary>The card « Durée de la séance » (#906).</summary>
    public DurationCard Duration { get; private set; } = null!;

    /// <summary>The state of the session the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>What to say when the session changed since.</summary>
    public string? Conflict { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        (Rpe, Version) = (Session.Rpe, EntryVersion.Of(Session.UpdatedAt));
        Duration = await DurationCard.Of(db, Session, DurationModel.PageUrl(Session.Id));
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
            if (EntryVersion.IsReplay(Request))
            {
                return EntryVersion.Conflict(Conflict, nameof(Version), Version);
            }

            Duration = await DurationCard.Of(db, Session, DurationModel.PageUrl(Session.Id));
            return Page();
        }

        var now = time.GetUtcNow();
        Session.Rate(Rpe, now);
        if (Source == "watch")
        {
            Session.DropTypedDuration(now);
        }

        await db.SaveChangesAsync();
        return Redirect(IndexModel.PageUrl(Session.Id));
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
        BackUrl = IndexModel.PageUrl(session.Id);
        return true;
    }
}
