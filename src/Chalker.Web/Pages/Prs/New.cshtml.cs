using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>Record a rep-max for a lift (#28).</summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class NewModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public Guid? Lift { get; set; }

    [BindProperty]
    public int? Reps { get; set; } = RepMaxRecord.RepChoices[0];

    [BindProperty]
    public string? Load { get; set; }

    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    public IReadOnlyList<(Guid Id, string Name)> Lifts { get; private set; } = [];

    public IReadOnlyList<RepMaxError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public RecordForm Form => new(Reps, Load, Date, Note, Today, Errors);

    public async Task OnGetAsync()
    {
        await Prepare();
        Date = Today;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await Prepare();
        // Values that do not bind (a date or number the browser mangled) arrive as null and are reported as missing.
        var (input, errors) = RepMaxInput.Validate(Reps, Load, Date, Note, Today);
        var liftKnown = Lift is { } id && Lifts.Any(l => l.Id == id);
        Errors = liftKnown ? errors : [RepMaxError.LiftRequired, .. errors];
        if (Errors.Count > 0)
        {
            return Page();
        }

        var record = RepMaxRecord.Create(Lift!.Value, input!, time.GetUtcNow());
        db.RepMaxRecords.Add(record);
        await db.SaveChangesAsync();
        return Redirect($"/lifts/{record.MovementId}?saved={record.Id}");
    }

    private async Task Prepare()
    {
        Today = await clock.Today();
        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).OrderBy(m => m.NameKey).Select(m => new { m.Id, m.Name }).ToListAsync();
        Lifts = [.. lifts.Select(l => (l.Id, l.Name))];
    }
}
