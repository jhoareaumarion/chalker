using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// My weights, newest first (#828), typed and received from Withings (#833). <c>?shown=n</c> shows the first n, as in
/// the sessions list.
/// </summary>
internal sealed class WeightsModel(ChalkerDbContext db) : PageModel
{
    /// <summary>
    /// The weights shown, whatever their source, newest first: by day, then time, a weight without a time first in its
    /// day (ADR 0058). A received weigh-in the athlete deleted is not one of them.
    /// </summary>
    public static IOrderedQueryable<BodyWeight> NewestFirst(IQueryable<BodyWeight> weights) => weights
        .Where(w => w.WeightKg != null)
        .OrderByDescending(w => w.MeasuredOn).ThenByDescending(w => w.MeasuredAt != null).ThenByDescending(w => w.MeasuredAt).ThenByDescending(w => w.Id);

    /// <summary>The weights typed by the athlete, the only ones the forms and « one weight a day » look at.</summary>
    public static IQueryable<BodyWeight> Typed(IQueryable<BodyWeight> weights) => weights.Where(w => w.Source == null);

    public const int PageSize = 30;

    public const string SavedKey = "WeightSaved";

    public const string ReplacedKey = "WeightReplaced";

    public IReadOnlyList<BodyWeight> Weights { get; private set; } = [];

    public int Shown { get; private set; }

    public bool HasMore { get; private set; }

    /// <summary>A weigh-in was received from Withings: the page says how to correct or delete one.</summary>
    public bool AnyReceived { get; private set; }

    [BindProperty(SupportsGet = true)]
    public bool Deleted { get; set; }

    /// <summary>The weight the last save kept, told once, and the one of the same day it replaced.</summary>
    public string? Saved { get; private set; }

    public string? Replaced { get; private set; }

    public async Task<IActionResult> OnGetAsync(int shown = PageSize)
    {
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        var weights = await NewestFirst(db.BodyWeights.AsNoTracking()).Take(Shown + 1).ToListAsync();
        if (weights.Count == 0)
        {
            return Redirect("/profile/weight/new");
        }

        (Weights, HasMore) = ([.. weights.Take(Shown)], weights.Count > Shown);
        AnyReceived = await db.BodyWeights.AnyAsync(w => w.Source != null && w.WeightKg != null);
        (Saved, Replaced) = (TempData[SavedKey] as string, TempData[ReplacedKey] as string);
        return Page();
    }
}
