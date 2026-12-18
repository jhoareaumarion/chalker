using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// Step 1 of the first arrival (#707, ADR 0044): « Sexe », « Homme » or « Femme ». The choice is required and checked by
/// the server; one already made is shown selected. It is the same field as in Profil.
/// </summary>
internal sealed class SexModel(ChalkerDbContext db) : PageModel
{
    public Sex? Sex { get; private set; }

    public bool Refused { get; private set; }

    public async Task OnGetAsync() => Sex = (await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == User.AthleteId()!.Value)).Sex;

    public async Task<IActionResult> OnPostAsync([FromForm(Name = "Sex")] string? sex)
    {
        var athlete = await db.Athletes.SingleAsync(a => a.Id == User.AthleteId()!.Value);
        if (!SexKey.TryParse(sex, out var chosen))
        {
            Refused = true;
            Sex = athlete.Sex;
            return Page();
        }

        athlete.ChooseSex(chosen);
        await db.SaveChangesAsync();
        return Redirect("/start/skills");
    }
}
