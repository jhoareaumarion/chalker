using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// « PR à tenter » (#1013, ADR 0064 section 4): every PR to attempt (ADR 0060), one card per lift in the order of the tile
/// « Force » of the home page, then the lifts to retest (ADR 0048 B7). It has no empty state: with nothing to show it
/// sends back to the home page. « Ignorer » stores the same dismissals as the lift page.
/// </summary>
internal sealed class AttemptsModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time) : PageModel
{
    /// <summary>A lift with PRs to attempt, and the plan of today or later that holds one of them.</summary>
    public sealed record Card(PrTryLine Line, (Guid SessionId, DateOnly On)? Planned);

    /// <summary>A lift and rep count to retest: its PR and the age of it in months.</summary>
    public sealed record Retest(Guid LiftId, string Name, string? PictogramSlug, int Reps, decimal LoadKg, int Months);

    public IReadOnlyList<Card> Cards { get; private set; } = [];

    public IReadOnlyList<Retest> Retests { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var today = await clock.Today();
        var attempts = (await PrAttemptsReader.Load(db, catalogue, today)).Lifts;
        var candidates = await RetestCandidates.Load(db, catalogue, today);
        if (attempts.Count == 0 && candidates.Count == 0)
        {
            return Redirect("/");
        }

        var lines = await PrTryLine.Of(db, catalogue, attempts);
        var cards = new List<Card>();
        foreach (var line in lines)
        {
            cards.Add(new Card(line, await PrAttemptsReader.PlanHolding(db, today, line.LiftId, line.Attempts)));
        }

        Cards = cards;
        var ids = candidates.Select(c => c.LiftId).ToList();
        var lifts = await db.Movements.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        Retests =
        [
            .. candidates.Select(c =>
            {
                var lift = lifts[c.LiftId];
                var seeded = lift.IsSeeded ? catalogue.Find(lift.NameKey) : null;
                return new Retest(lift.Id, lift.Name, seeded is null ? null : BodyMap.BodyMapMarkup.Slug(seeded.Name), c.Reps, c.Pr.LoadKg, RetestCandidates.Months(c, today));
            }),
        ];
        return Page();
    }

    /// <summary>
    /// « Ignorer » on a card (#1013): hides the whole lift, one row per rep count, each until a set gives a higher
    /// estimate there, as the lift page does for one. A lift with nothing to attempt stores nothing. Back to the page,
    /// which sends on to the home page when nothing is left.
    /// </summary>
    public async Task<IActionResult> OnPostIgnoreAsync(Guid id)
    {
        if (!await db.Movements.AnyAsync(m => m.Id == id && m.IsLift))
        {
            return NotFound();
        }

        var read = await PrAttemptsReader.Load(db, catalogue, await clock.Today(), id);
        var now = time.GetUtcNow();
        var stored = await db.PrAttemptDismissals.Where(d => d.MovementId == id).ToListAsync();
        foreach (var attempt in read.Lifts.SelectMany(l => l.Attempts))
        {
            if (stored.FirstOrDefault(d => d.Reps == attempt.Reps) is { } row)
            {
                row.Ignore(attempt.EstimateKg, now);
            }
            else
            {
                db.PrAttemptDismissals.Add(new PrAttemptDismissal(id, attempt.Reps, attempt.EstimateKg, now));
            }
        }

        await db.SaveChangesAsync();
        return Redirect("/prs/attempts");
    }
}
