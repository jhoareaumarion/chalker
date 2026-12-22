using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// My weights, newest first (#828), typed and received from Withings (#833). <c>?shown=n</c> shows the first n, as in
/// the sessions list. It holds the setting that shows the weight beside the records, or hides it (#890, ADR 0059).
/// </summary>
internal sealed class WeightsModel(ChalkerDbContext db) : SettingsPageModel(db)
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

    /// <summary>The weight shows beside the records (#890).</summary>
    public bool WithPrs { get; private set; } = true;

    /// <summary>The setting was just saved: the focus goes back to it.</summary>
    [BindProperty(SupportsGet = true)]
    public bool WithPrsSaved { get; set; }

    public const string Show = "show";

    public const string Hide = "hide";

    /// <summary>The weight the last save kept, told once, and the one of the same day it replaced.</summary>
    public string? Saved { get; private set; }

    public string? Replaced { get; private set; }

    public async Task<IActionResult> OnGetAsync(int shown = PageSize)
    {
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        var weights = await NewestFirst(Db.BodyWeights.AsNoTracking()).Take(Shown + 1).ToListAsync();
        if (weights.Count == 0)
        {
            return Redirect("/profile/weight/new");
        }

        (Weights, HasMore) = ([.. weights.Take(Shown)], weights.Count > Shown);
        AnyReceived = await Db.BodyWeights.AnyAsync(w => w.Source != null && w.WeightKg != null);
        WithPrs = (await Load(tracked: false))?.ShowsWeightWithPrs ?? true;
        (Saved, Replaced) = (TempData[SavedKey] as string, TempData[ReplacedKey] as string);
        return Page();
    }

    /// <summary>« Afficher » or « Masquer », saved as soon as it is chosen (sessions.js).</summary>
    public async Task<IActionResult> OnPostWithPrsAsync([FromForm(Name = "WeightWithPrs")] string? choice)
    {
        if (await Load(tracked: true) is not { } athlete)
        {
            return NotFound();
        }

        if (choice is not (Show or Hide))
        {
            return BadRequest();
        }

        athlete.ShowWeightWithPrs(choice == Show);
        await Db.SaveChangesAsync();
        return Redirect("/profile/weight?withPrsSaved=true");
    }
}
