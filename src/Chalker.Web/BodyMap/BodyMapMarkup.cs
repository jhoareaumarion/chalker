using System.Text.RegularExpressions;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.BodyMap;

/// <summary>
/// The muscle map (design system, components/muscle-map.md): the reference drawing, written inline with each
/// muscle's <c>data-intensity</c> set from a movement's levels. Colours come from the stylesheet only.
/// </summary>
internal static partial class BodyMapMarkup
{
    private static readonly (string Defs, string Map) Template = Load();

    /// <summary>The gradients, once per page before the first map.</summary>
    public static IHtmlContent Defs { get; } =
        new HtmlString($"""<svg class="bm-defs" aria-hidden="true" focusable="false">{Template.Defs}</svg>""");

    /// <summary>
    /// One map. <paramref name="prefix"/> makes its ids unique in the page. Muscles the levels do not name stay at intensity 0.
    /// <paramref name="palette"/> is the colours of the map: empty for the orange of the sessions, "volume" for the volume of the
    /// muscle review (its gradients are in the defs).
    /// </summary>
    public static IHtmlContent Render(MuscleLevels levels, string prefix, string palette = "")
    {
        var intensity = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var muscle in levels.Support)
        {
            intensity[muscle] = 1;
        }

        foreach (var muscle in levels.Secondary)
        {
            intensity[muscle] = 2;
        }

        foreach (var muscle in levels.Principal)
        {
            intensity[muscle] = 3;
        }

        // Parts without a muscle id first: once prefixed, a muscle part would match this pattern too.
        var map = Unworked().Replace(Template.Map, m => $"""<g id="{prefix}-{m.Groups["id"].Value}" data-intensity="0">""");
        map = Muscle().Replace(map, m =>
            $"""<g id="{prefix}-{m.Groups["id"].Value}" data-intensity="{intensity.GetValueOrDefault(m.Groups["muscle"].Value)}">""");
        map = Side().Replace(map, m => $"""<g id="{prefix}-{m.Groups["side"].Value}">""");
        return new HtmlString(palette.Length == 0 ? map : map.Replace("""<svg class="bodymap" """, $"""<svg class="bodymap map-{palette}" """, StringComparison.Ordinal));
    }

    /// <summary>A slug for map ids: the name key with anything but letters and digits as hyphens.</summary>
    public static string Slug(string name) => NotSlug().Replace(Movement.KeyOf(name), "-").Trim('-');

    private static (string Defs, string Map) Load()
    {
        using var stream = typeof(BodyMapMarkup).Assembly.GetManifestResourceStream("body-map.svg")
            ?? throw new InvalidOperationException("body-map.svg is not embedded in the build.");
        var svg = new StreamReader(stream).ReadToEnd();

        var defsStart = svg.IndexOf("<defs>", StringComparison.Ordinal);
        var defsEnd = svg.IndexOf("</defs>", StringComparison.Ordinal) + "</defs>".Length;
        var mapStart = svg.IndexOf("""<svg class="bodymap" """, StringComparison.Ordinal);
        var outerEnd = svg.LastIndexOf("</svg>", StringComparison.Ordinal);
        var mapEnd = svg.LastIndexOf("</svg>", outerEnd - 1, StringComparison.Ordinal) + "</svg>".Length;
        return (svg[defsStart..defsEnd], svg[mapStart..mapEnd]);
    }

    [GeneratedRegex("""<g id="(?<id>[a-z-]+)" data-muscle="(?<muscle>[a-z]+)" data-intensity="0">""")]
    private static partial Regex Muscle();

    [GeneratedRegex("""<g id="(?<id>[a-z-]+)" data-intensity="0">""")]
    private static partial Regex Unworked();

    [GeneratedRegex("""<g id="(?<side>front|back)">""")]
    private static partial Regex Side();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();
}
