using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// One of my sessions on its own page (#34, #211): every field of the session and its parts, under the rules of
/// creation. "Précédent" and saving lead to the list at that session. On the day of a plan and after it, saving
/// validates the plan (#204). Another athlete's session is not found (ADR 0005).
/// </summary>
internal sealed class EditModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time) : SessionFormModel(db, clock, catalogue, time)
{
    /// <summary>The session edited is a plan whose day has come: saving it marks it done (#204).</summary>
    private bool _validating;

    private bool _planning;

    public override bool Planning => _planning;

    /// <summary>A plan being validated can instead be moved to later; a done session never becomes a plan.</summary>
    public override bool CanPlan => _validating;

    public override (string Heading, string Submit) Texts => _validating ? ("Validate.Title", "Validate.Submit")
        : _planning ? ("Edit.Title.Plan", "Edit.Submit")
        : ("Edit.Title", "Edit.Submit");

    /// <summary>The list at the session's card.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (await Find(id) is not { } session)
        {
            return NotFound();
        }

        await Open(session);
        Date = session.PerformedOn.ToDateTime(session.PerformedAt);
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

        await Open(session);
        if (await Submit() is not { } input)
        {
            return Page();
        }

        session.Replace(input, Now);
        await Db.SaveChangesAsync();
        return await ShowSession(session);
    }

    /// <summary>Before its day a plan stays one; from that day on, saving validates it.</summary>
    private async Task Open(Session session)
    {
        await Prepare();
        _validating = session.IsPlanned && session.PerformedOn <= Today;
        _planning = session.IsPlanned && !_validating;
        BackUrl = await IndexModel.CardUrl(Db, session);
    }

    private async Task<Session?> Find(Guid id) => await Db.Sessions
        .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery()
        .SingleOrDefaultAsync(s => s.Id == id);
}
