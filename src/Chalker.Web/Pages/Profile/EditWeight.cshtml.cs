using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// Corrects one of my typed weights (#828). Another athlete's weight is not found (ADR 0005), nor a received weigh-in,
/// which is corrected at Withings (ADR 0058).
/// </summary>
[Changes]
internal sealed class EditWeightModel(ChalkerDbContext db, Clock clock) : WeightFormModel(db, clock)
{
    public Guid Id { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var weight = await WeightsModel.Typed(Db.BodyWeights.AsNoTracking()).SingleOrDefaultAsync(w => w.Id == id);
        if (weight is null)
        {
            return NotFound();
        }

        await ReadToday();
        (Id, Weight, Date) = (id, MeasureField.Kg(weight.WeightKg), weight.MeasuredOn);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        var weight = await WeightsModel.Typed(Db.BodyWeights).SingleOrDefaultAsync(w => w.Id == id);
        if (weight is null)
        {
            return NotFound();
        }

        Id = id;
        return await Save(weight) ?? Page();
    }
}
