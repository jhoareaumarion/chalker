using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>The number of sessions a week the athlete aims at, or none (#613).</summary>
[Changes]
internal sealed class TargetModel(ChalkerDbContext db) : SettingsPageModel(db)
{
    /// <summary>The target as the radio buttons send it: <c>none</c> or a number from 1 to 7.</summary>
    [BindProperty(Name = "Target")]
    public string? Choice { get; set; }

    /// <summary>The target shown as chosen; null for none.</summary>
    public int? Target { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        Target = athlete.WeeklyTarget;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        int? target = null;
        if (Choice != "none")
        {
            if (!int.TryParse(Choice, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return BadRequest();
            }

            target = number;
        }

        if (!athlete.ChooseWeeklyTarget(target))
        {
            return BadRequest();
        }

        await Db.SaveChangesAsync();
        return RedirectToPage("Index", new { targetSaved = true });
    }
}
