using System.Text.Encodings.Web;
using System.Xml.Linq;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What a chart of the site draws, for the subjects of the charts: a line for each element, with its name, its class, its
/// coordinates and its text. What never changes from a drawing to another is left out.
/// </summary>
internal static class Drawing
{
    private static readonly HashSet<string> Fixed =
        ["class", "viewBox", "role", "rx", "text-anchor", "vector-effect", "aria-hidden", "focusable", "preserveAspectRatio"];

    public static IReadOnlyList<string> Of(IHtmlContent chart)
    {
        using var text = new StringWriter();
        chart.WriteTo(text, HtmlEncoder.Default);
        return [.. XDocument.Parse(text.ToString()).Root!.DescendantsAndSelf().Select(Line)];
    }

    private static string Line(XElement element)
    {
        var name = element.Name.LocalName + string.Concat((element.Attribute("class")?.Value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(c => "." + c));
        var values = element.Attributes().Where(a => !Fixed.Contains(a.Name.LocalName)).Select(a => $"{a.Name.LocalName}={a.Value}");
        return string.Join(' ', [name, .. values, .. element.HasElements || element.Value.Length == 0 ? [] : new[] { element.Value }]);
    }
}

/// <summary>Texts given as their key and what fills them, « Trends.Chart.Now|1 240 »: the texts are not compared here.</summary>
internal sealed class Keys<T> : IStringLocalizer<T>
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments] => new(name, string.Join('|', [name, .. arguments]));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
