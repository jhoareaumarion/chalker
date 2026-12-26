using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// Deletes one of my weights after confirmation (#828). A weigh-in received from Withings keeps its row without its
/// values, so that the next read does not bring it back (#833, ADR 0058). Another athlete's weight is not found (ADR 0005).
/// </summary>
[Changes]
internal sealed class DeleteWeightModel(ChalkerDbContext db, Clock clock) : PageModel
{
    public BodyWeight Weight { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid id) => await Find(id) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        if (Weight.Received)
        {
            Weight.Forget(await clock.Now());
        }
        else
        {
            db.BodyWeights.Remove(Weight);
        }

        await db.SaveChangesAsync();
        return await db.BodyWeights.AnyAsync(w => w.WeightKg != null) ? Redirect("/profile/weight?deleted=true") : Redirect("/profile?weightDeleted=true");
    }

    private async Task<bool> Find(Guid id)
    {
        Weight = (await db.BodyWeights.SingleOrDefaultAsync(w => w.Id == id && w.WeightKg != null))!;
        return Weight is not null;
    }
}
