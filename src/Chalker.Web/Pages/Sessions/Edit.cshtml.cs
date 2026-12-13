using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Correct one of my sessions (#34): every field of the session and its parts, under the rules of creation.
/// Another athlete's session is not found (ADR 0005).
/// </summary>
internal sealed class EditModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time) : SessionFormModel(db, clock, catalogue, time)
{
    public override (string Heading, string Submit) Texts => ("Edit.Title", "Edit.Submit");

    public Guid Id { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (await Find(id) is not { } session)
        {
            return NotFound();
        }

        await Prepare();
        Date = session.PerformedOn;
        Notes = session.Notes;
        Parts = [.. session.Parts.OrderBy(p => p.Position).Select(PartForm.From)];
        FillLines();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (await Find(id) is not { } session)
        {
            return NotFound();
        }

        await Prepare();
        if (await Submit() is not { } input)
        {
            return Page();
        }

        session.Replace(input, Now);
        await Db.SaveChangesAsync();
        return await ShowSession(session);
    }

    private async Task<Session?> Find(Guid id)
    {
        Id = id;
        return await Db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
    }
}
