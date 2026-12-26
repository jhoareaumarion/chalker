using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>Delete one of my records after confirmation (#40). Another athlete's record is not found (ADR 0005).</summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class DeleteModel(ChalkerDbContext db, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common) : PageModel
{
    public RepMaxRecord Record { get; private set; } = null!;

    public string LiftName { get; private set; } = "";

    /// <summary>The state of the record the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>What to say when the record changed since.</summary>
    public string? Conflict { get; private set; }

    private string Saved(RepMaxRecord record) => common["Conflict.Saved", $"{record.Reps}RM · {record.LoadKg.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture)} kg · {record.PerformedOn.ToString(common["Date.Long"], System.Globalization.CultureInfo.CurrentCulture)}"];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        Version = EntryVersion.Of(Record.UpdatedAt);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            // Already deleted: what the phone asked for is done (#200).
            return EntryVersion.IsReplay(Request) ? Redirect("/prs") : NotFound();
        }

        if (EntryVersion.Changed(Version, Record.UpdatedAt))
        {
            (Conflict, Version) = (Saved(Record), EntryVersion.Of(Record.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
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
