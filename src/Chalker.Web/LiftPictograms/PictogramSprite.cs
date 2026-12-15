using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.LiftPictograms;

/// <summary>An embedded sprite of pictograms, each symbol written inline as a decorative drawing.</summary>
internal static partial class PictogramSprite
{
    public static Dictionary<string, HtmlString> Load(string resource) =>
        Drawings(resource).ToDictionary(
            d => d.Key,
            d => new HtmlString($"""<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false">{d.Value}</svg>"""),
            StringComparer.Ordinal);

    /// <summary>The drawing of each symbol, without its svg element, by symbol id.</summary>
    public static Dictionary<string, string> Drawings(string resource)
    {
        using var stream = typeof(PictogramSprite).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is not embedded in the build.");
        var svg = new StreamReader(stream).ReadToEnd();

        return Symbol().Matches(svg).ToDictionary(m => m.Groups["id"].Value, m => m.Groups["drawing"].Value, StringComparer.Ordinal);
    }

    [GeneratedRegex("""<symbol id="(?<id>[a-z0-9-]+)" viewBox="0 0 48 48">(?<drawing>.*?)</symbol>""")]
    private static partial Regex Symbol();
}
