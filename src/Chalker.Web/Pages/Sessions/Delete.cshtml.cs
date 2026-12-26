using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Delete one of my sessions after confirmation (#34), with its parts and sets. Another athlete's session is not found (ADR 0005).</summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class DeleteModel(ChalkerDbContext db, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common, PartText text) : PageModel
{
    public Session Session { get; private set; } = null!;

    public IReadOnlyList<SessionPart> Parts { get; private set; } = [];

    /// <summary>The names of the lifts the session was planned for (ADR 0046), which name it.</summary>
    public IReadOnlyList<string> PlannedLifts { get; private set; } = [];

    /// <summary>The session's page.</summary>
    public string CancelUrl { get; private set; } = "/sessions";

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

        Version = EntryVersion.Of(Session.UpdatedAt);
        CancelUrl = IndexModel.PageUrl(Session.Id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            // Already deleted: what the phone asked for is done (#200).
            return EntryVersion.IsReplay(Request) ? Redirect("/sessions") : NotFound();
        }

        if (EntryVersion.Changed(Version, Session.UpdatedAt))
        {
            (Conflict, Version) = (common["Conflict.Saved", SessionSummary.Of(Session, common, text)], EntryVersion.Of(Session.UpdatedAt));
            CancelUrl = IndexModel.PageUrl(Session.Id);
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
        }

        db.Sessions.Remove(Session);
        await db.SaveChangesAsync();
        return Redirect("/sessions");
    }

    private async Task<bool> Find(Guid id)
    {
        var session = await db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return false;
        }

        Session = session;
        Parts = [.. session.Parts.OrderBy(p => p.Position)];
        PlannedLifts = await db.PlannedLiftNames(session.PlannedLifts);
        return true;
    }
}
