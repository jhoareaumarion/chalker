using Microsoft.AspNetCore.Html;

namespace Chalker.Web.LiftPictograms;

/// <summary>
/// The pictogram of a catalogue lift (design system, components/lift-pictogram.md): the reference drawing,
/// written inline. Decorative, always next to the lift's name. Colours come from the stylesheet only.
/// </summary>
internal static class LiftPictogram
{
    private static readonly Dictionary<string, HtmlString> Drawings = PictogramSprite.Load("lift-pictograms.svg");

    /// <summary>The drawing for a lift's slug, or null when the sprite has none.</summary>
    public static IHtmlContent? Render(string slug) => Drawings.GetValueOrDefault(slug);
}
