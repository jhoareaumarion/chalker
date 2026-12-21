using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Pages.Profile;

/// <summary>What adding and correcting a weight share (#828): the fields as typed, the rules, and one typed weight a day.</summary>
internal abstract class WeightFormModel(ChalkerDbContext db, Clock clock) : PageModel
{
    [BindProperty]
    public string? Weight { get; set; }

    [BindProperty]
    public DateOnly? Date { get; set; }

    public DateOnly Today { get; private set; }

    public IReadOnlyList<BodyWeightError> Errors { get; private set; } = [];

    /// <summary>No weight was given yet.</summary>
    public bool First { get; protected set; }

    protected ChalkerDbContext Db => db;

    protected async Task ReadToday() => Today = await clock.Today();

    /// <summary>
    /// Saves what was typed in <paramref name="corrected"/>, or in a new weight. The weight already on that day gives way,
    /// and the history says which. Returns null when a value is refused.
    /// </summary>
    protected async Task<IActionResult?> Save(BodyWeight? corrected)
    {
        await ReadToday();
        (var input, Errors) = BodyWeightInput.Validate(Weight, Date, Today);
        if (input is null)
        {
            return null;
        }

        var now = await clock.Now();
        // One typed weight a day: the weigh-ins received that day stay beside it (ADR 0058).
        var sameDay = await WeightsModel.Typed(db.BodyWeights).SingleOrDefaultAsync(w => w.MeasuredOn == input.MeasuredOn);
        // The message is told once, in the protected cookie of TempData: a weight never goes in an address, which is logged.
        TempData[WeightsModel.SavedKey] = MeasureField.Kg(input.WeightKg);
        if (sameDay is not null && sameDay.Id != corrected?.Id)
        {
            if (sameDay.WeightKg != input.WeightKg)
            {
                TempData[WeightsModel.ReplacedKey] = MeasureField.Kg(sameDay.WeightKg);
            }

            // The row of the day takes the values; the one corrected, which leaves its own day, goes.
            sameDay.Correct(input, now);
            if (corrected is not null)
            {
                db.BodyWeights.Remove(corrected);
            }
        }
        else if (corrected is not null)
        {
            corrected.Correct(input, now);
        }
        else
        {
            db.BodyWeights.Add(BodyWeight.Typed(input, now));
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (corrected is null && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two taps on « Enregistrer »: the other request has just added the weight of that day, which this one takes over.
            db.ChangeTracker.Clear();
            return await Save(corrected);
        }

        return Redirect("/profile/weight");
    }
}
