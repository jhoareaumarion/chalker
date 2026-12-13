using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.LiftPictograms;

/// <summary>An embedded sprite of pictograms, each symbol written inline as a decorative drawing.</summary>
internal static partial class PictogramSprite
{
    public static Dictionary<string, HtmlString> Load(string resource)
    {
        using var stream = typeof(PictogramSprite).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is not embedded in the build.");
        var svg = new StreamReader(stream).ReadToEnd();

        return Symbol().Matches(svg).ToDictionary(
            m => m.Groups["id"].Value,
            m => new HtmlString($"""<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false">{m.Groups["drawing"].Value}</svg>"""),
            StringComparer.Ordinal);
    }

    [GeneratedRegex("""<symbol id="(?<id>[a-z0-9-]+)" viewBox="0 0 48 48">(?<drawing>.*?)</symbol>""")]
    private static partial Regex Symbol();
}
