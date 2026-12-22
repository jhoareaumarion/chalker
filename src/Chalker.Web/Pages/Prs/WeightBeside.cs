using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The athlete's weight beside their records (#890, ADR 0059), or null when it does not show: the athlete hid it on the
/// page « Poids », has no weigh-in, or the page is fetched for the copies kept on the phone, which carry no weight
/// (ADR 0059, « Privacy and offline »).
/// </summary>
internal static class WeightBeside
{
    /// <summary>Sent by the service worker when it fetches a page for the copies (sw.js).</summary>
    public const string CopyHeader = "Chalker-Copy";

    /// <summary>
    /// A page fetched for the copies: the service worker says so, and, should an older one not, its fetch is not a
    /// navigation, which every page an athlete opens is. Only a GET can be such a copy: a script's POST asks for an
    /// answer it shows at once, as the card of a lift in a PR session (#891).
    /// </summary>
    public static bool IsCopy(HttpRequest request) =>
        request.Headers.ContainsKey(CopyHeader)
        || (HttpMethods.IsGet(request.Method) && request.Headers.TryGetValue("Sec-Fetch-Mode", out var mode) && mode.ToString() != "navigate");

    /// <summary>
    /// The athlete did not hide the weight on the page « Poids », whether or not there is anything to show: what the tab
    /// « Progrès » follows (ADR 0063), in the copies too.
    /// </summary>
    public static async Task<bool> Shown(ChalkerDbContext db, HttpContext http) =>
        http.User.AthleteId() is { } id && await db.Athletes.AsNoTracking().AnyAsync(a => a.Id == id && a.ShowsWeightWithPrs);

    public static async Task<WeightOfDay?> Load(ChalkerDbContext db, HttpContext http)
    {
        if (IsCopy(http.Request) || !await Shown(db, http))
        {
            return null;
        }

        var weights = WeightOfDay.Of(await db.BodyWeights.AsNoTracking().Where(w => w.WeightKg != null).ToListAsync());
        return weights.IsEmpty ? null : weights;
    }
}
