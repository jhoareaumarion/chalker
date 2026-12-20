using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>My weights, newest first (#828). <c>?shown=n</c> shows the first n, as in the sessions list.</summary>
internal sealed class WeightsModel(ChalkerDbContext db) : PageModel
{
    public const int PageSize = 30;

    public const string SavedKey = "WeightSaved";

    public const string ReplacedKey = "WeightReplaced";

    public IReadOnlyList<BodyWeight> Weights { get; private set; } = [];

    public int Shown { get; private set; }

    public bool HasMore { get; private set; }

    [BindProperty(SupportsGet = true)]
    public bool Deleted { get; set; }

    /// <summary>The weight the last save kept, told once, and the one of the same day it replaced.</summary>
    public string? Saved { get; private set; }

    public string? Replaced { get; private set; }

    public async Task<IActionResult> OnGetAsync(int shown = PageSize)
    {
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        var weights = await db.BodyWeights.AsNoTracking().OrderByDescending(w => w.MeasuredOn).Take(Shown + 1).ToListAsync();
        if (weights.Count == 0)
        {
            return Redirect("/profile/weight/new");
        }

        (Weights, HasMore) = ([.. weights.Take(Shown)], weights.Count > Shown);
        (Saved, Replaced) = (TempData[SavedKey] as string, TempData[ReplacedKey] as string);
        return Page();
    }
}
