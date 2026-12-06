using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Lifts;

/// <summary>
/// One lift. For now (#28) it shows what a record just saved means; #36 adds the history.
/// <c>?saved=</c> names one of the athlete's own records: another athlete's, or an unknown one, is not found.
/// </summary>
internal sealed class LiftModel(ChalkerDbContext db, Clock clock) : PageModel
{
    public string Name { get; private set; } = "";

    public Guid Id { get; private set; }

    public RepMaxRecord? Saved { get; private set; }

    public EntryOutcome? Outcome { get; private set; }

    public DateOnly Today { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? saved)
    {
        var lift = await db.Movements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && m.IsLift);
        if (lift is null)
        {
            return NotFound();
        }

        Id = lift.Id;
        Name = lift.Name;
        Today = DateOnly.FromDateTime(clock.Now.DateTime);

        if (saved is not null)
        {
            Saved = await db.RepMaxRecords.AsNoTracking().SingleOrDefaultAsync(r => r.Id == saved && r.MovementId == id);
            if (Saved is null)
            {
                return NotFound();
            }

            var records = await db.RepMaxRecords.AsNoTracking()
                .Where(r => r.MovementId == id && r.Reps == Saved.Reps)
                .ToListAsync();
            Outcome = PrRules.OnEntry(Saved, records);
        }

        return Page();
    }
}
