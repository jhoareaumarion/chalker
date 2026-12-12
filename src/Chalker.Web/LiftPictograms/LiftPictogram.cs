using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.LiftPictograms;

/// <summary>
/// The pictogram of a catalogue lift (design system, components/lift-pictogram.md): the reference drawing,
/// written inline. Decorative, always next to the lift's name. Colours come from the stylesheet only.
/// </summary>
internal static partial class LiftPictogram
{
    private static readonly Dictionary<string, HtmlString> Drawings = Load();

    /// <summary>The drawing for a lift's slug, or null when the sprite has none.</summary>
    public static IHtmlContent? Render(string slug) => Drawings.GetValueOrDefault(slug);

    private static Dictionary<string, HtmlString> Load()
    {
        using var stream = typeof(LiftPictogram).Assembly.GetManifestResourceStream("lift-pictograms.svg")
            ?? throw new InvalidOperationException("lift-pictograms.svg is not embedded in the build.");
        var svg = new StreamReader(stream).ReadToEnd();

        return Symbol().Matches(svg).ToDictionary(
            m => m.Groups["id"].Value,
            m => new HtmlString($"""<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false">{m.Groups["drawing"].Value}</svg>"""),
            StringComparer.Ordinal);
    }

    [GeneratedRegex("""<symbol id="(?<id>[a-z-]+)" viewBox="0 0 48 48">(?<drawing>.*?)</symbol>""")]
    private static partial Regex Symbol();
}
