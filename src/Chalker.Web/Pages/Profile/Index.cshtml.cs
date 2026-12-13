using System.Globalization;
using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

internal sealed class IndexModel(ChalkerDbContext db, Clock clock) : PageModel
{
    // The image build sets the version (Dockerfile); the SDK may append "+<commit>", which is not shown.
    private static readonly string Version = typeof(IndexModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public string AppVersion { get; } = Version;

    public string DisplayName { get; private set; } = "";

    public DateTimeOffset JoinedAt { get; private set; }

    /// <summary>The default box height, dumbbell and kettlebell (#98), as the radio buttons send them.</summary>
    [BindProperty]
    public string? Box { get; set; }

    [BindProperty]
    public string? Dumbbell { get; set; }

    [BindProperty]
    public string? Kettlebell { get; set; }

    /// <summary>Whether the defaults were just saved.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Saved { get; set; }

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
            await db.SaveChangesAsync();
            return RedirectToPage(new { saved = true });
        }

        Refused = true;
        Show(athlete);
        return Page();
    }

    private async Task<Athlete?> Load(bool tracked)
    {
        var id = User.AthleteId();
        var athletes = tracked ? db.Athletes : db.Athletes.AsNoTracking();
        return id is null ? null : await athletes.SingleOrDefaultAsync(a => a.Id == id);
    }

    private void Show(Athlete athlete)
    {
        DisplayName = athlete.DisplayName;
        JoinedAt = clock.ToLocal(athlete.JoinedAt);
        (BoxCm, DumbbellKg, KettlebellKg) = (athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg);
    }

    private static decimal? Parse(string? text) =>
        decimal.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
}
