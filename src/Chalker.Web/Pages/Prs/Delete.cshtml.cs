using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>Delete one of my records after confirmation (#40). Another athlete's record is not found (ADR 0005).</summary>
internal sealed class DeleteModel(ChalkerDbContext db) : PageModel
{
    public RepMaxRecord Record { get; private set; } = null!;

    public string LiftName { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(Guid id) => await Find(id) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        db.RepMaxRecords.Remove(Record);
        await db.SaveChangesAsync();
        return Redirect($"/lifts/{Record.MovementId}?reps={Record.Reps}");
    }

    private async Task<bool> Find(Guid id)
    {
        var found = await db.RepMaxRecords
            .Join(db.Movements, r => r.MovementId, m => m.Id, (r, m) => new { Record = r, m.Name })
            .SingleOrDefaultAsync(x => x.Record.Id == id);
        if (found is null)
        {
            return false;
        }

        Record = found.Record;
        LiftName = found.Name;
        return true;
    }
}
