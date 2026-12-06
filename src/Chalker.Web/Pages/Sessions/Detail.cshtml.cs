using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One of my sessions with its parts in order (#26), with their movements (#60). Another athlete's session is not found (ADR 0005).</summary>
internal sealed class DetailModel(ChalkerDbContext db, MovementCatalogue catalogue) : PageModel
{
    public Session Session { get; private set; } = null!;

    public IReadOnlyList<SessionPart> Parts { get; private set; } = [];

    /// <summary>The muscles the session worked (#61, ADR 0014), or null when none of its movements has levels.</summary>
    public MuscleLevels? Muscles { get; private set; }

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

        Session = session;
        Parts = [.. session.Parts.OrderBy(p => p.Position)];
        Muscles = SessionMuscles.Combine(Parts.Select(MovementsOf));
        return Page();
    }

    /// <summary>The levels of a part's movements: a Strength part's lift, another part's listed movements.</summary>
    private IReadOnlyList<MuscleLevels?> MovementsOf(SessionPart part) => part switch
    {
        // ADR 0017: a Force part's movements are its distinct lifts.
        StrengthPart strength => [.. strength.LiftIds().Select(id => Levels(strength.SetsOf(id)[0].Lift))],
        // A movement counts once in its part even on several lines (ADR 0015).
        // A rest line is not a movement and takes no share (#95).
        _ => [.. part.Movements.OrderBy(m => m.Position).Where(m => !IsRest(m.Movement)).DistinctBy(m => m.MovementId).Select(m => Levels(m.Movement))],
    };

    private bool IsRest(Movement? movement) => movement is { CreatedByAthleteId: null } && catalogue.Find(movement.NameKey)?.IsRest == true;

    /// <summary>Only a seeded movement has levels; one an athlete added has none, even under a seeded name.</summary>
    private MuscleLevels? Levels(Movement? movement) =>
        movement is { CreatedByAthleteId: null } ? catalogue.Find(movement.NameKey)?.Muscles : null;
}
