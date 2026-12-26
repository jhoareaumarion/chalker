using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>Adds a weight (#828): today's, and the last weight, are proposed.</summary>
[Changes]
internal sealed class NewWeightModel(ChalkerDbContext db, Clock clock) : WeightFormModel(db, clock)
{
    public async Task OnGetAsync()
    {
        await ReadToday();
        Date = Today;
        var last = await Last();
        Weight = last is { } kg ? MeasureField.Kg(kg) : null;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await Save(corrected: null) is { } saved)
        {
            return saved;
        }

        await Last();
        return Page();
    }

    private async Task<decimal?> Last()
    {
        // A received weigh-in is not proposed: its 2 decimals are more than a typed weight takes (ADR 0058).
        var last = await WeightsModel.NewestFirst(WeightsModel.Typed(Db.BodyWeights)).Select(w => w.WeightKg).FirstOrDefaultAsync();
        First = last is null;
        return last;
    }
}
