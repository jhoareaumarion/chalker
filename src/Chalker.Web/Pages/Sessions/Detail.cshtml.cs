using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One of my sessions with its parts in order (#26), with their movements (#60). Another athlete's session is not found (ADR 0005).</summary>
internal sealed class DetailModel(ChalkerDbContext db) : PageModel
{
    public Session Session { get; private set; } = null!;

    public IReadOnlyList<SessionPart> Parts { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Lift)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return NotFound();
        }

        Session = session;
        Parts = [.. session.Parts.OrderBy(p => p.Position)];
        return Page();
    }
}
