using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Skills;

/// <summary>The order of the skillset tiles on my home page, changed one step at a time. No script is needed.</summary>
[Changes]
internal sealed class OrderModel(ChalkerDbContext db, SkillCatalogue catalogue) : PageModel
{
    public IReadOnlyList<Skillset> Skillsets { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load();
        if (athlete is null)
        {
            return NotFound();
        }

        Skillsets = athlete.InMyOrder(catalogue.Skillsets);
        return Page();
    }

    /// <param name="move">"pulling:-1" moves that skillset one place up, "pulling:1" one place down.</param>
    public async Task<IActionResult> OnPostAsync(string? move)
    {
        var athlete = await Load();
        if (athlete is null)
        {
            return NotFound();
        }

        if (move?.Split(':') is not [var key, var text]
            || !int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var step)
            || !athlete.MoveSkillset(catalogue.Skillsets, key, step))
        {
            return BadRequest();
        }

        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    private async Task<Athlete?> Load()
    {
        var id = User.AthleteId();
        return await db.Athletes.SingleOrDefaultAsync(a => a.Id == id);
    }
}
