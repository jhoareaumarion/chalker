using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>The athlete's height (#828, ADR 0057): one value, in whole centimetres, which can be removed.</summary>
[Changes]
internal sealed class HeightModel(ChalkerDbContext db) : SettingsPageModel(db)
{
    [BindProperty]
    public string? Height { get; set; }

    /// <summary>A height is saved: it can be removed.</summary>
    public bool Given { get; private set; }

    public bool Refused { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        Given = athlete.HeightCm is not null;
        Height = athlete.HeightCm?.ToString(CultureInfo.InvariantCulture);
        return Page();
    }

    /// <summary>Without the script, an emptied field removes the height.</summary>
    public Task<IActionResult> OnPostAsync() => string.IsNullOrWhiteSpace(Height) ? OnPostRemoveAsync() : Save();

    public async Task<IActionResult> OnPostRemoveAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        athlete.ChooseHeight(null);
        await Db.SaveChangesAsync();
        return RedirectToPage("Index", new { heightRemoved = true });
    }

    private async Task<IActionResult> Save()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (!int.TryParse(Height!.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var cm) || !athlete.ChooseHeight(cm))
        {
            (Given, Refused) = (athlete.HeightCm is not null, true);
            return Page();
        }

        await Db.SaveChangesAsync();
        return RedirectToPage("Index", new { heightSaved = true });
    }
}
