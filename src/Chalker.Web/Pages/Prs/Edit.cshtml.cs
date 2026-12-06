using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>Correct one of my records (#40), under the rules of #28. Another athlete's record is not found (ADR 0005).</summary>
internal sealed class EditModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
{
    [BindProperty]
    public int? Reps { get; set; }

    [BindProperty]
    public string? Load { get; set; }

    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    public Guid Id { get; private set; }

    public string LiftName { get; private set; } = "";

    public IReadOnlyList<RepMaxError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public RecordForm Form => new(Reps, Load, Date, Note, Today, Errors);

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var record = await Find(id);
        if (record is null)
        {
            return NotFound();
        }

        Reps = record.Reps;
        Load = record.LoadKg.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
        Date = record.PerformedOn;
        Note = record.Note;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        var record = await Find(id);
        if (record is null)
        {
            return NotFound();
        }

        var (input, errors) = RepMaxInput.Validate(Reps, Load, Date, Note, Today);
        if (input is null)
        {
            Errors = errors;
            return Page();
        }

        record.Correct(input, time.GetUtcNow());
        await db.SaveChangesAsync();
        return Redirect($"/lifts/{record.MovementId}?reps={record.Reps}");
    }

    private async Task<RepMaxRecord?> Find(Guid id)
    {
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        var found = await db.RepMaxRecords
            .Join(db.Movements, r => r.MovementId, m => m.Id, (r, m) => new { Record = r, m.Name })
            .SingleOrDefaultAsync(x => x.Record.Id == id);
        Id = id;
        LiftName = found?.Name ?? "";
        return found?.Record;
    }
}
