using Microsoft.Extensions.Localization;

namespace Chalker.Web.Operations;

/// <summary>
/// The watches an athlete has connected, at least one (#983, ADR 0062 section 5), and how a text names them: the brand
/// when there is one, « de montre » or both brands when there are two.
/// </summary>
internal sealed record ConnectedWatches(IReadOnlyList<WearableApp> Apps)
{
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
