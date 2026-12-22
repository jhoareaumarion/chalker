using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Operations;

/// <summary>
/// The watches an athlete has connected, at least one (#983, ADR 0062 section 5), and how a text names them: the brand
/// when there is one, « de montre » or both brands when there are two.
/// </summary>
internal sealed record ConnectedWatches(IReadOnlyList<WearableApp> Apps)
{
    /// <summary>
    /// The source line of one record (ADR 0062 section 6): the brand, then the model when it is known
    /// (« Garmin Forerunner 265 », its number kept with its name).
    /// </summary>
    public static string Source(string provider, string? device = null)
    {
        var brand = WearableApp.Find(provider)?.Name ?? provider;
        return device is null ? brand : brand + " " + Regex.Replace(device, @" (?=\d+$)", "\u00a0", RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    /// <summary>The source line of what is drawn from several records: « Polar », « Polar et Garmin »; null when they come from no watch.</summary>
    public static string? SourcesOf(IEnumerable<string> providers, IStringLocalizer text)
    {
        var from = providers.ToHashSet(StringComparer.Ordinal);
        return WearableApp.Watches.Where(w => from.Contains(w.Key)).ToList() is { Count: > 0 } apps ? new ConnectedWatches(apps).All(text) : null;
    }

    private WearableApp First => Apps[0];

    private bool Several => Apps.Count > 1;

    /// <summary>After « séance »: « Polar », « de montre ».</summary>
    public string OfSession(IStringLocalizer text) => Several ? text["Watch.Any"].Value : First.Name;

    /// <summary>« Polar », « Polar et Garmin ».</summary>
    public string All(IStringLocalizer text) => Several ? text["Watch.And", First.Name, Apps[1].Name].Value : First.Name;

    /// <summary>« Polar », « Polar ou Garmin ».</summary>
    public string Either(IStringLocalizer text) => Several ? text["Watch.Or", First.Name, Apps[1].Name].Value : First.Name;

    /// <summary>« Chercher ma séance Polar », « Chercher ma séance ».</summary>
    public string Search(IStringLocalizer text) => Several ? text["Run.Watch.Search.Any"].Value : text["Run.Watch.Search", First.Name].Value;

    /// <summary>What to do before searching: sync the watch with its own app.</summary>
    public string Sync(IStringLocalizer text) => text["Run.Watch.Sync." + (Several ? "any" : First.Key)].Value;
}
