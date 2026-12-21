using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The apps catalogue (#855): one tile per app Chalker can connect or will connect, filtered by name with a plain GET
/// (case and accents ignored, as the lift catalogue). Tiles come in three groups: connectable, « Bientôt », already
/// connected; alphabetical inside each. Adding an app is one entry of <see cref="Entries"/> and its two resource keys.
/// </summary>
internal sealed class AppsModel(ChalkerDbContext db, ChalkerSettings settings, WearablesAccount account, IStringLocalizer<Apps> t) : SettingsPageModel(db)
{
    public enum AppStatus
    {
        Connectable,
        Soon,
        Connected,
    }

    /// <summary>An app of the catalogue. <c>ConnectPath</c> is where its connection starts; null while it is not available.</summary>
    internal sealed record Entry(string Key, string? ConnectPath = null, string? Icon = null);

    public sealed record Tile(Entry Entry, string Name, string Brings, AppStatus Status);

    private const int QueryMaxLength = 60;

    /// <summary>Every app, in no particular order: the page sorts them.</summary>
    internal static readonly IReadOnlyList<Entry> Entries =
    [
        new("Withings", WearableApp.Withings.ConnectPath, WearableApp.Withings.Icon),
        new("Polar", WearableApp.Polar.ConnectPath, WearableApp.Polar.Icon),
        new("Strava", Icon: "assets/strava.png"),
        new("Garmin", Icon: "assets/garmin.png"),
        new("Google Fit", Icon: "assets/google-fit.png"),
        new("Samsung Health", Icon: "assets/samsung-health.png"),
    ];

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Query { get; set; }

    /// <summary>The search as applied: trimmed, null when empty.</summary>
    public string? Filter { get; private set; }

    public IReadOnlyList<Tile> Tiles { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (settings.Wearables is null || await Load(tracked: false) is not { } athlete)
        {
            return NotFound();
        }

        Filter = string.IsNullOrWhiteSpace(Query) ? null : Query.Trim();
        if (Filter?.Length > QueryMaxLength)
        {
            Filter = Filter[..QueryMaxLength];
        }

        var connected = (await account.States(athlete, HttpContext.RequestAborted)).Where(s => s.Listed).Select(s => s.App.Name).ToHashSet();
        var key = Filter is null ? "" : MovementChoices.SearchKey(Filter);
        Tiles = [.. Entries
            .Select(e => new Tile(e, t[e.Key + ".Name"].Value, t[e.Key + ".Brings"].Value, connected.Contains(e.Key) ? AppStatus.Connected : e.ConnectPath is null ? AppStatus.Soon : AppStatus.Connectable))
            .Where(tile => MovementChoices.SearchKey(tile.Name).Contains(key, StringComparison.Ordinal))
            .OrderBy(tile => tile.Status)
            .ThenBy(tile => MovementChoices.SearchKey(tile.Name), StringComparer.Ordinal)];
        return Page();
    }
}
