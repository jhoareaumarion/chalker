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
}
