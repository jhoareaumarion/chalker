using Chalker.Web.BodyMap;
using Chalker.Web.LiftPictograms;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.FigurePictograms;

/// <summary>
/// The stick figure of a movement, a skill or a skillset (design system, components/figure-pictogram.md), written
/// inline like a <see cref="LiftPictogram"/>. Decorative, always next to the name.
/// </summary>
internal static class FigurePictogram
{
    private static readonly Dictionary<string, HtmlString> Drawings = PictogramSprite.Load("figure-pictograms.svg");

    /// <summary>The drawing for a skill's key, or null when the sprite has none.</summary>
    public static IHtmlContent? Skill(string key) => Drawings.GetValueOrDefault(key);

    /// <summary>The drawing for a skillset's key, or null when the sprite has none.</summary>
    public static IHtmlContent? Skillset(string key) => Drawings.GetValueOrDefault($"family-{key}");

    /// <summary>The drawing of a seeded movement, or null when the sprite has none.</summary>
    public static IHtmlContent? Seeded(string name) => Drawings.GetValueOrDefault(BodyMapMarkup.Slug(name));

    /// <summary>The one figure of the movements athletes add.</summary>
    public static IHtmlContent Neutral => Drawings["neutral"];

    private static readonly Dictionary<string, string> Symbols = PictogramSprite.Drawings("figure-pictograms.svg");

    /// <summary>The symbol of a movement: its own when the sprite has one, else the neutral figure.</summary>
    public static string SymbolOf(string movementName) => BodyMapMarkup.Slug(movementName) is var slug && Symbols.ContainsKey(slug) ? slug : "neutral";

    /// <summary>
    /// A movement's figure as a reference to its symbol in <see cref="Defs"/>, so that a page draws each figure once
    /// however many lines use it.
    /// </summary>
    public static IHtmlContent Use(string movementName) =>
        new HtmlString($"""<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false"><use href="#fig-{SymbolOf(movementName)}"/></svg>""");

    /// <summary>The symbols the figures of these movements refer to, once per page, before the first of them.</summary>
    public static IHtmlContent Defs(IEnumerable<string> movementNames) => new HtmlString(
        $"""<svg class="bm-defs" data-figure-defs aria-hidden="true" focusable="false">{string.Concat(movementNames.Select(SymbolOf).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(id => $"""<symbol id="fig-{id}" viewBox="0 0 48 48">{Symbols[id]}</symbol>"""))}</svg>""");
}
