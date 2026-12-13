using Chalker.Web.LiftPictograms;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.SkillPictograms;

/// <summary>
/// The pictogram of a skill or of a family (design system, components/skill-pictogram.md), drawn like a
/// <see cref="LiftPictogram"/>. Decorative, always next to the name.
/// </summary>
internal static class SkillPictogram
{
    private static readonly Dictionary<string, HtmlString> Drawings = PictogramSprite.Load("skill-pictograms.svg");

    /// <summary>The drawing for a skill's key, or null when the sprite has none.</summary>
    public static IHtmlContent? Skill(string key) => Drawings.GetValueOrDefault(key);

    /// <summary>The drawing for a family's key, or null when the sprite has none.</summary>
    public static IHtmlContent? Family(string key) => Drawings.GetValueOrDefault($"family-{key}");
}
