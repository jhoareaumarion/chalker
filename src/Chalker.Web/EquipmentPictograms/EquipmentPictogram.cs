using Chalker.Web.LiftPictograms;
using Microsoft.AspNetCore.Html;

namespace Chalker.Web.EquipmentPictograms;

/// <summary>
/// The pictogram of an implement of the movement catalogue (design system, components/equipment.md), drawn like a
/// <see cref="LiftPictogram"/>. Decorative, always next to the name.
/// </summary>
internal static class EquipmentPictogram
{
    private static readonly Dictionary<string, HtmlString> Drawings = PictogramSprite.Load("equipment-pictograms.svg");

    /// <summary>The drawing for an implement's name, or null when the sprite has none.</summary>
    public static IHtmlContent? Of(string implement) => Drawings.GetValueOrDefault(implement);
}
