using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>Deletes one of my weights after confirmation (#828). Another athlete's weight is not found (ADR 0005).</summary>
internal sealed class DeleteWeightModel(ChalkerDbContext db) : PageModel
{
    public BodyWeight Weight { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid id) => await Find(id) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await Find(id))
        {
            return NotFound();
        }

        db.BodyWeights.Remove(Weight);
        await db.SaveChangesAsync();
        return await db.BodyWeights.AnyAsync() ? Redirect("/profile/weight?deleted=true") : Redirect("/profile?weightDeleted=true");
    }

    private async Task<bool> Find(Guid id)
    {
        Weight = (await db.BodyWeights.SingleOrDefaultAsync(w => w.Id == id))!;
        return Weight is not null;
    }
}
