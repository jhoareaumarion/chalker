using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// One session on a page of its own (#558): all that its card on the list showed when it opened, and its actions. The
/// list leads here; going back returns to the list at the session's card. Another athlete's session is not found
/// (ADR 0005).
/// </summary>
internal sealed class DetailModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, BenchmarkCatalogue benchmarks, ChalkerSettings settings) : PageModel
{
    public IndexModel.Row Row { get; private set; } = null!;

    public DateOnly Today { get; private set; }

    /// <summary>The list at the session's card.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    /// <summary>The PRs the save that landed here has recorded, told once (#545).</summary>
    public IReadOnlyList<IndexModel.Recorded> PrsRecorded { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var session = await IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => s.Id == id)).SingleOrDefaultAsync();
        if (session is null)
        {
            return NotFound();
        }

        Today = await clock.Today();
        PrsRecorded = await IndexModel.LoadRecorded(db, TempData);
        Row = (await IndexModel.Of(db, catalogue, benchmarks, settings, User.AthleteId()!.Value, [session]))[0];
        BackUrl = await IndexModel.CardUrl(db, session);
        return Page();
    }
}
