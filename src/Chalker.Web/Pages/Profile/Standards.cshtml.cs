using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>The default box height, dumbbell and kettlebell (#98).</summary>
[Changes]
internal sealed class StandardsModel(ChalkerDbContext db) : SettingsPageModel(db)
{
    /// <summary>The values, as the radio buttons send them.</summary>
    [BindProperty]
    public string? Box { get; set; }

    [BindProperty]
    public string? Dumbbell { get; set; }

    [BindProperty]
    public string? Kettlebell { get; set; }

    /// <summary>Whether a value sent was not a standard one.</summary>
    public bool Refused { get; private set; }

    public decimal BoxCm { get; private set; }

    public decimal DumbbellKg { get; private set; }

    public decimal KettlebellKg { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var athlete = await Load(tracked: false);
        if (athlete is null)
        {
            return NotFound();
        }

        Show(athlete);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (Parse(Box) is { } box && Parse(Dumbbell) is { } dumbbell && Parse(Kettlebell) is { } kettlebell && athlete.ChooseDefaults(box, dumbbell, kettlebell))
        {
            await Db.SaveChangesAsync();
            return RedirectToPage("Index", new { saved = true });
        }

        Refused = true;
        Show(athlete);
        return Page();
    }

    private void Show(Chalker.Domain.Athlete athlete) =>
        (BoxCm, DumbbellKg, KettlebellKg) = (athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg);

    private static decimal? Parse(string? text) =>
        decimal.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
}
