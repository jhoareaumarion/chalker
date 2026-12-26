using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>The settings of a run: countdown (#267), rest between parts (#332) and bar (#333).</summary>
[Changes]
internal sealed class RunModel(ChalkerDbContext db) : SettingsPageModel(db)
{
    /// <summary>The get-ready countdown, as the radio buttons send it.</summary>
    [BindProperty]
    public short Countdown { get; set; }

    /// <summary>The athlete's bar, as the radio buttons send it; absent leaves it.</summary>
    [BindProperty]
    public short? Bar { get; set; }

    /// <summary>The rest between two parts of a run, in seconds.</summary>
    [BindProperty]
    public short PartRest { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        (Countdown, Bar, PartRest) = (athlete.CountdownSeconds, athlete.BarKg, athlete.PartRestSeconds);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (!athlete.ChooseCountdown(Countdown) || !athlete.ChoosePartRest(PartRest) || (Bar is { } bar && !athlete.ChooseBar(bar)))
        {
            return BadRequest();
        }

        await Db.SaveChangesAsync();
        return RedirectToPage("Index", new { countdownSaved = true });
    }
}
