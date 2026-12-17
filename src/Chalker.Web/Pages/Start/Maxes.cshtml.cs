using Chalker.Domain;
using Chalker.Web.Auth;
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
/// one invalid value saves nothing. The athlete can add other lifts of the catalogue (#513): each one becomes a tile
/// below the six, carried by the form from one page to the next since nothing is stored before "Terminer". The step also
/// asks « Homme » or « Femme » for the benchmark loads (#624): saved with "Terminer", blank is no choice.
/// </summary>
internal sealed class MaxesModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
{
    /// <summary>The lifts offered, in the catalogue's names.</summary>
    internal static readonly string[] LiftNames = ["Back squat", "Front squat", "Deadlift", "Strict press", "Clean", "Snatch"];

    /// <summary>One lift's field: the slug is the field's name and id, the pictogram's key.</summary>
    public sealed record Tile(string Slug, string Name, string? Load, RepMaxError? Error, bool Added = false)
    {
        /// <summary>The field's name and id: a lift of the catalogue never clashes with the page's own fields.</summary>
        public string Field => Added ? "extra-" + Slug : Slug;
    }

    /// <summary>A tile with the text of its error, for the partial that draws it.</summary>
    public sealed record TileView(Tile Tile, string? ErrorText);

    [BindProperty]
    public DateOnly? Date { get; set; }

    /// <summary>The choice of « Homme » or « Femme » as the form sent it; null when blank.</summary>
    public BenchmarkLoads? BenchmarkLoads { get; private set; }

    public IReadOnlyList<Tile> Tiles { get; private set; } = [];

    /// <summary>The slugs of the lifts added, sent back by the form.</summary>
    public IReadOnlyList<string> Added => [.. Tiles.Where(t => t.Added).Select(t => t.Slug)];

    public DateOnly Today { get; private set; }

    public RepMaxError? DateError { get; private set; }

    public int ErrorCount => Tiles.Count(t => t.Error is not null) + (DateError is null ? 0 : 1);

    public async Task OnGetAsync()
    {
        Today = await clock.Today();
        Date = Today;
        Tiles = [.. LiftNames.Select(n => new Tile(BodyMapMarkup.Slug(n), n, null, null))];
    }

    /// <summary>
    /// Back from the list of other lifts: the form as it was left, with the lifts added, and nothing saved or checked.
    /// </summary>
    public async Task<IActionResult> OnPostBackAsync()
    {
        Today = await clock.Today();
        BenchmarkLoads = ChosenLoads(out _);
        Tiles = [.. Typed(await ExtraLifts.Added(db, Request.Form)).Select(t => new Tile(t.Slug, t.Name, t.Load, null, t.Added))];
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Today = await clock.Today();
        BenchmarkLoads = ChosenLoads(out var valid);
        if (!valid)
        {
            return BadRequest();
        }

        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var typed = Typed(await ExtraLifts.Added(db, Request.Form));
        var filled = typed.Where(t => !string.IsNullOrWhiteSpace(t.Load)).ToList();
        if (filled.Count == 0)
        {
            await SaveLoads();
            return Redirect("/start/done");
        }

        var checkedTiles = filled.Select(t => (t.Slug, Result: RepMaxInput.Validate(1, t.Load, Date, null, Today))).ToDictionary(t => t.Slug, t => t.Result);
        // The date is the same for every lift: its error is reported once.
        DateError = checkedTiles.Values.SelectMany(r => r.Errors).Where(e => RecordForm.FieldOf(e) == "date").Cast<RepMaxError?>().FirstOrDefault();
        Tiles = [.. typed.Select(t => new Tile(t.Slug, t.Name, t.Load, checkedTiles.TryGetValue(t.Slug, out var r) ? r.Errors.Where(e => RecordForm.FieldOf(e) == "load").Cast<RepMaxError?>().FirstOrDefault() : null, t.Added))];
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

        await SaveLoads();
        await db.SaveChangesAsync();
        return Redirect($"/start/done?on={Date!.Value:yyyy-MM-dd}");
    }

    private BenchmarkLoads? ChosenLoads(out bool valid)
    {
        var key = Request.Form["BenchmarkLoads"].ToString();
        valid = key.Length == 0 || BenchmarkLoadsKey.TryParse(key, out _);
        return key.Length > 0 && BenchmarkLoadsKey.TryParse(key, out var loads) ? loads : null;
    }

    /// <summary>Saves the choice of loads, if there is one; blank leaves the athlete's setting as it is.</summary>
    private async Task SaveLoads()
    {
        if (BenchmarkLoads is { } loads && User.AthleteId() is { } id)
        {
            (await db.Athletes.SingleAsync(a => a.Id == id)).ChooseBenchmarkLoads(loads);
            await db.SaveChangesAsync();
        }
    }

    /// <summary>The loads typed for the six lifts then for the lifts added, as the form sent them.</summary>
    private List<(string Slug, string Name, string Load, bool Added)> Typed(IReadOnlyList<(string Slug, string Name)> added) =>
    [
        .. LiftNames.Select(n => (BodyMapMarkup.Slug(n), n, Request.Form[BodyMapMarkup.Slug(n)].ToString(), false)),
        .. added.Select(a => (a.Slug, a.Name, Request.Form["extra-" + a.Slug].ToString(), true)),
    ];
}
