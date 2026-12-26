using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Profile;

/// <summary>The time zone that defines "now" and "today" for the athlete (#124).</summary>
[Changes]
internal sealed class TimeZoneModel(ChalkerDbContext db, Clock clock, ChalkerSettings settings) : SettingsPageModel(db)
{
    /// <summary>The zones the athlete can choose, by identifier.</summary>
    public IReadOnlyList<string> Zones { get; private set; } = [];

    /// <summary>The athlete's zone, as the select sends it.</summary>
    [BindProperty]
    public string? Zone { get; set; }

    /// <summary>Whether the zone sent is not one of the list.</summary>
    public bool Refused { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        await Show();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var athlete = await Load(tracked: true);
        if (athlete is null)
        {
            return NotFound();
        }

        if (Zone is not null && AllZones().Contains(Zone))
        {
            athlete.ChooseTimeZone(Zone);
            await Db.SaveChangesAsync();
            return RedirectToPage("Index", new { zoneSaved = true });
        }

        Refused = true;
        await Show();
        return Page();
    }

    private async Task Show()
    {
        Zones = AllZones();
        Zone = (await clock.Zone()).Id;
    }

    // The system's list has America/Montreal only as America/Toronto; #124 asks for it by name.
    private IReadOnlyList<string> AllZones() =>
    [
        .. TimeZoneInfo.GetSystemTimeZones().Select(z => z.Id)
            .Append("America/Montreal")
            .Append(settings.TimeZone.Id)
            .Distinct()
            .Order(StringComparer.Ordinal),
    ];
}
