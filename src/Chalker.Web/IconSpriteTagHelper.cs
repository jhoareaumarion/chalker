using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Chalker.Web;

/// <summary>
/// Adds the file version to every <c>&lt;use href="/assets/icons.svg#..."&gt;</c>, as asp-append-version does for
/// the stylesheets and scripts. Files under /assets are cached as immutable for a year, so without the version a
/// browser keeps the sprite it first loaded and an icon added later, such as i-minus, draws nothing.
/// </summary>
[HtmlTargetElement("use", Attributes = "href")]
public sealed class IconSpriteTagHelper(IFileVersionProvider versions) : TagHelper
{
    private const string Sprite = "/assets/icons.svg";

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!output.Attributes.TryGetAttribute("href", out var attribute))
        {
            return;
        }

        var href = attribute.Value is HtmlString html ? html.Value : attribute.Value as string;
        if (href is null || !href.StartsWith(Sprite + "#", StringComparison.Ordinal))
        {
            return;
        }

        var versioned = versions.AddFileVersionToPath(ViewContext.HttpContext.Request.PathBase, Sprite);
        output.Attributes.SetAttribute("href", versioned + href[Sprite.Length..]);
    }
}
