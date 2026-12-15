using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Pages.Prs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// Step 2 of the first arrival (#447, ADR 0044): the 1RMs the athlete already knows on the six main lifts, one optional
/// load each and one shared date. Every filled field becomes a 1RM record with the rules of "Enregistrer un max" (#40);
/// one invalid value saves nothing.
/// </summary>
internal sealed class MaxesModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
{
    /// <summary>The lifts offered, in the catalogue's names.</summary>
    internal static readonly string[] LiftNames = ["Back squat", "Front squat", "Deadlift", "Strict press", "Clean", "Snatch"];

    /// <summary>One lift's field: the slug is the field's name and id, the pictogram's key.</summary>
    public sealed record Tile(string Slug, string Name, string? Load, RepMaxError? Error);

    [BindProperty]
    public DateOnly? Date { get; set; }

    public IReadOnlyList<Tile> Tiles { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public RepMaxError? DateError { get; private set; }

    public int ErrorCount => Tiles.Count(t => t.Error is not null) + (DateError is null ? 0 : 1);

    public async Task OnGetAsync()
    {
        Today = await clock.Today();
        Date = Today;
        Tiles = [.. LiftNames.Select(n => new Tile(BodyMapMarkup.Slug(n), n, null, null))];
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Today = await clock.Today();
        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var typed = LiftNames.Select(n => (Slug: BodyMapMarkup.Slug(n), Name: n, Load: Request.Form[BodyMapMarkup.Slug(n)].ToString())).ToList();
        var filled = typed.Where(t => !string.IsNullOrWhiteSpace(t.Load)).ToList();
        if (filled.Count == 0)
        {
            return Redirect("/start/done");
        }

        var checkedTiles = filled.Select(t => (t.Slug, Result: RepMaxInput.Validate(1, t.Load, Date, null, Today))).ToDictionary(t => t.Slug, t => t.Result);
        // The date is the same for every lift: its error is reported once.
        DateError = checkedTiles.Values.SelectMany(r => r.Errors).Where(e => RecordForm.FieldOf(e) == "date").Cast<RepMaxError?>().FirstOrDefault();
        Tiles = [.. typed.Select(t => new Tile(t.Slug, t.Name, t.Load, checkedTiles.TryGetValue(t.Slug, out var r) ? r.Errors.Where(e => RecordForm.FieldOf(e) == "load").Cast<RepMaxError?>().FirstOrDefault() : null))];
        if (ErrorCount > 0)
        {
            return Page();
        }

        var now = time.GetUtcNow();
        foreach (var (slug, result) in checkedTiles)
        {
            var name = typed.Single(t => t.Slug == slug).Name;
            var lift = lifts.Single(l => l.NameKey == Movement.KeyOf(name));
            db.RepMaxRecords.Add(RepMaxRecord.Create(lift.Id, result.Value!, now));
        }

        await db.SaveChangesAsync();
        return Redirect($"/start/done?on={Date!.Value:yyyy-MM-dd}");
    }
}
