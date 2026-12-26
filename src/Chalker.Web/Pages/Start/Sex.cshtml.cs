using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Pages.Profile;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// Step 1 of the first arrival, « Ton profil » (#707, #836, ADR 0044, ADR 0057): the sex, required, then the height and
/// the weight, both optional. They are the fields of Profil, and what is already saved is shown.
/// </summary>
[Changes]
internal sealed class SexModel(ChalkerDbContext db, Clock clock) : PageModel
{
    public Sex? Sex { get; private set; }

    public string? Height { get; private set; }

    public string? Weight { get; private set; }

    /// <summary>No weight was given yet.</summary>
    public bool FirstWeight { get; private set; }

    public bool SexRefused { get; private set; }

    public bool HeightRefused { get; private set; }

    public bool WeightRefused { get; private set; }

    public async Task OnGetAsync()
    {
        var athlete = await Me();
        var last = await LastWeight();
        (Sex, Height) = (athlete.Sex, athlete.HeightCm?.ToString(CultureInfo.InvariantCulture));
        (Weight, FirstWeight) = (last is null ? null : MeasureField.Kg(last.WeightKg), last is null);
    }

    public async Task<IActionResult> OnPostAsync([FromForm(Name = "Sex")] string? sex, [FromForm] string? height, [FromForm] string? weight)
    {
        var athlete = await Me();
        var last = await LastWeight();
        var kg = BodyWeightInput.Read(weight);
        int? cm = int.TryParse(height?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed) ? typed : null;
        SexRefused = !SexKey.TryParse(sex, out var chosen);
        HeightRefused = !string.IsNullOrWhiteSpace(height) && cm is not (>= Athlete.MinHeightCm and <= Athlete.MaxHeightCm);
        WeightRefused = !string.IsNullOrWhiteSpace(weight) && kg is null;
        if (SexRefused || HeightRefused || WeightRefused)
        {
            // Nothing is saved until the whole step is valid; what was given stays in the form.
            (Sex, Height, Weight, FirstWeight) = (SexRefused ? athlete.Sex : chosen, height, weight, last is null);
            return Page();
        }

        athlete.ChooseSex(chosen);
        athlete.ChooseHeight(cm);
        await SetTodaysWeight(kg, last);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two taps on « Continuer »: the other request has just added today's weight.
            db.ChangeTracker.Clear();
            return await OnPostAsync(sex, height, weight);
        }

        return Redirect("/start/skills");
    }

    /// <summary>A weight already the latest is not added again, whatever its day; « Retirer » removes the one of today only.</summary>
    private async Task SetTodaysWeight(decimal? kg, BodyWeight? last)
    {
        if (kg == last?.WeightKg)
        {
            return;
        }

        var now = await clock.Now();
        var today = DateOnly.FromDateTime(now.DateTime);
        var todays = last?.MeasuredOn == today ? last : null;
        if (kg is null)
        {
            if (todays is not null)
            {
                db.BodyWeights.Remove(todays);
            }

            return;
        }

        var input = new BodyWeightInput.Valid(kg.Value, today);
        if (todays is null)
        {
            db.BodyWeights.Add(BodyWeight.Typed(input, now));
        }
        else
        {
            todays.Correct(input, now);
        }
    }

    private Task<Athlete> Me() => db.Athletes.SingleAsync(a => a.Id == User.AthleteId()!.Value);

    /// <summary>The latest typed weight: what this step shows and changes ignores the weigh-ins received (ADR 0058).</summary>
    private Task<BodyWeight?> LastWeight() => WeightsModel.NewestFirst(WeightsModel.Typed(db.BodyWeights)).FirstOrDefaultAsync();
}
