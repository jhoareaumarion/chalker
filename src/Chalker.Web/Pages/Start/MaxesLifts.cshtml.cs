using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Chalker.Web.Data;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// The other lifts of step 2 (#513): every lift of the catalogue but the six, each with a button that adds it to the
/// maxes form or, once added, removes it. The form is carried in hidden fields and nothing is saved here: a press
/// shows the page again, "Valider" goes back to step 2.
/// </summary>
internal sealed class MaxesLiftsModel(ChalkerDbContext db) : PageModel
{
    public sealed record Row(string Slug, string Name, bool IsAdded);

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    /// <summary>What the form carries: the date and the loads typed, apart from those of lifts just removed.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Carried { get; private set; } = [];

    public int AddedCount => Rows.Count(r => r.IsAdded);

    /// <summary>Only a form shows this page; going back to it lands here, as the browser asks for the address again.</summary>
    public IActionResult OnGet() => Redirect("/start/maxes");

    public async Task OnPostAsync(string? toggle)
    {
        var catalogue = await ExtraLifts.Catalogue(db);
        var added = (await ExtraLifts.Added(db, Request.Form)).Select(l => l.Slug).ToHashSet();
        if (toggle is not null && catalogue.Any(l => l.Slug == toggle) && !added.Remove(toggle))
        {
            added.Add(toggle);
        }

        Rows = [.. catalogue.Select(l => new Row(l.Slug, l.Name, added.Contains(l.Slug)))];
        var fields = MaxesModel.LiftNames.Select(n => Chalker.Web.BodyMap.BodyMapMarkup.Slug(n)).Concat(added.Select(a => "extra-" + a));
        Carried =
        [
            new("Date", Request.Form["Date"].ToString()),
            new("BenchmarkLoads", Request.Form["BenchmarkLoads"].ToString()),
            .. fields.Select(f => new KeyValuePair<string, string>(f, Request.Form[f].ToString())),
            .. Rows.Where(r => r.IsAdded).Select(r => new KeyValuePair<string, string>(ExtraLifts.AddedField, r.Slug)),
        ];
    }
}
