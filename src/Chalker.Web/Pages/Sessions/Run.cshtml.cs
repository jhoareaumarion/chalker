using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A planned session done step by step (#265, ADR 0032): every step is rendered, and /assets/run.js shows one at a
/// time. Another athlete's session is not found (ADR 0005). A done session, or one of a later day, is not run.
/// </summary>
internal sealed class RunModel(ChalkerDbContext db, Clock clock) : PageModel
{
    /// <summary>A part with its steps and the letter it goes by in the row of parts; null for a warm-up.</summary>
    public sealed record Block(SessionPart Part, char? Letter, IReadOnlyList<RunStep> Steps);

    public Session Session { get; private set; } = null!;

    public IReadOnlyList<Block> Blocks { get; private set; } = [];

    public string BackUrl { get; private set; } = "/sessions";

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return NotFound();
        }

        BackUrl = await IndexModel.CardUrl(db, session);
        if (!session.IsPlanned || session.PerformedOn > await clock.Today())
        {
            return Redirect(BackUrl);
        }

        Session = session;
        var letter = 'A';
        Blocks = [.. SessionRun.Steps(session).GroupBy(s => s.Part).Select(g => new Block(g.Key, g.Key.IsWarmup ? null : letter++, [.. g]))];
        return Page();
    }
}
