using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Delete one of my sessions after confirmation (#34), with its parts and sets. Another athlete's session is not found (ADR 0005).</summary>
internal sealed class DeleteModel(ChalkerDbContext db) : PageModel
{
    public Session Session { get; private set; } = null!;

    public IReadOnlyList<SessionPart> Parts { get; private set; } = [];

    /// <summary>The list at the session's card.</summary>
    public string CancelUrl { get; private set; } = "/sessions";

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        CancelUrl = await IndexModel.CardUrl(db, Session);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        db.Sessions.Remove(Session);
        await db.SaveChangesAsync();
        return Redirect("/sessions");
    }

    private async Task<bool> Find(Guid id)
    {
        var session = await db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return false;
        }

        Session = session;
        Parts = [.. session.Parts.OrderBy(p => p.Position)];
        return true;
    }
}
