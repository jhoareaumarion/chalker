using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>Correct one of my records (#40), under the rules of #28. Another athlete's record is not found (ADR 0005).</summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class EditModel(ChalkerDbContext db, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common, Clock clock, TimeProvider time) : PageModel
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

    /// <summary>Named by the form for a record deleted meanwhile, which is then recreated (#200).</summary>
    public Guid LiftId { get; private set; }

    public IReadOnlyList<RepMaxError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public RecordForm Form => new(Reps, Load, Date, Note, Today, Errors);

    /// <summary>The state of the record the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>What to say when the record changed since.</summary>
    public string? Conflict { get; private set; }

    private string Saved(RepMaxRecord record) => common["Conflict.Saved", $"{record.Reps}RM · {record.LoadKg.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture)} kg · {record.PerformedOn.ToString(common["Date.Long"], System.Globalization.CultureInfo.CurrentCulture)}"];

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
        Version = EntryVersion.Of(record.UpdatedAt);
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

        if (EntryVersion.Changed(Version, record.UpdatedAt))
        {
            (Conflict, Version) = (Saved(record), EntryVersion.Of(record.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
        }

        record.Correct(input, time.GetUtcNow());
        await db.SaveChangesAsync();
        return Redirect($"/lifts/{record.MovementId}?reps={record.Reps}");
    }

    private async Task<RepMaxRecord?> Find(Guid id)
    {
        Today = await clock.Today();
        var found = await db.RepMaxRecords
            .Join(db.Movements, r => r.MovementId, m => m.Id, (r, m) => new { Record = r, m.Name })
            .SingleOrDefaultAsync(x => x.Record.Id == id);
        Id = id;
        LiftName = found?.Name ?? "";
        LiftId = found?.Record.MovementId ?? default;
        return found?.Record;
    }
}
