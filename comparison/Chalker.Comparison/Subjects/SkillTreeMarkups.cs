using System.Globalization;
using System.Text.Encodings.Web;
using System.Xml.Linq;
using Chalker.Domain;
using Chalker.Web.Pages.Skills;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What the tree of the site draws and says (<see cref="SkillTreeMarkup"/>), read back from its SVG, with the texts of its
/// resource files.
/// </summary>
internal sealed class SkillTreeMarkups : Subject
{
    private static readonly SkillCatalogue Tree = MadeUp.Skills;
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A new athlete", []);
        yield return Of("Every skill", Tree.All.ToDictionary(s => s.Key, s => s.Full));
        yield return Of("Every first rep", Tree.All.ToDictionary(s => s.Key, s => s.Levels[0]));
        yield return Of("Started skills, one level before the goal", Tree.All.ToDictionary(s => s.Key, s => s.Levels[Math.Max(0, s.Levels.Count - 2)]));
        yield return Of("The second level of each skill, one skill in two", Tree.All.Where((_, i) => i % 2 == 0).ToDictionary(s => s.Key, s => s.Levels[Math.Min(1, s.Levels.Count - 1)]));

        string[] names = [.. Tree.All.Select(s => s.Name), "Toes-to-bar kipping", "A - b", "Trailing- ", "abcdefghijklm no", "Muscle-up", "x-\u00a0y", ""];
        yield return new("Names cut in lines", new { names }, () => names.Select(SkillTreeMarkup.Wrap));
    }

    private static Case Of(string name, Dictionary<string, int> levels) => new(name, new { levels }, () =>
    {
        var progress = new SkillProgress(Tree, levels);
        var markup = new SkillTreeMarkup(Tree, progress, SessionTextData.Texts<Web.Resources.Skills>());
        return new
        {
            skillsets = Tree.Skillsets.Select(f => Read(markup.Skillset(f.Key))),
            all = Read(markup.All()),
        };
    });

    private static object Read(Microsoft.AspNetCore.Html.IHtmlContent content)
    {
        using var written = new StringWriter(CultureInfo.InvariantCulture);
        content.WriteTo(written, HtmlEncoder.Default);
        var svg = XElement.Parse(written.ToString(), LoadOptions.PreserveWhitespace);
        var lines = svg.Elements(Svg + "g").Single(g => (string?)g.Attribute("aria-hidden") == "true");
        var arrows = lines.Elements(Svg + "polygon").ToList();
        return new
        {
            width = (int)svg.Attribute("width")!,
            height = (int)svg.Attribute("height")!,
            title = svg.Element(Svg + "title")!.Value,
            headers = svg.Elements(Svg + "g").Where(g => g.Attribute("id") is not null).Select(g =>
            {
                var rule = g.Element(Svg + "line")!;
                return new
                {
                    skillset = ((string)g.Attribute("id")!)["fam-".Length..],
                    x = (int)rule.Attribute("x1")!,
                    width = (int)rule.Attribute("x2")! - (int)rule.Attribute("x1")!,
                    name = g.Elements(Svg + "text").First().Value,
                    count = g.Elements(Svg + "text").Last().Value,
                };
            }),
            edges = lines.Elements(Svg + "path").Select((path, i) => new
            {
                path = (string)path.Attribute("d")!,
                arrow = (string)arrows[i].Attribute("points")!,
                pending = ((string)path.Attribute("class")!).EndsWith(" is-pending", StringComparison.Ordinal),
            }),
            boxes = svg.Elements(Svg + "a").Select(Box),
        };
    }

    private static object Box(XElement a)
    {
        var css = ((string)a.Attribute("class")!).Split(' ');
        var rect = a.Element(Svg + "rect")!;
        var level = a.Elements(Svg + "text").SingleOrDefault(t => (string?)t.Attribute("class") == "lv-glyph");
        var arc = a.Elements(Svg + "circle").SingleOrDefault(c => (string?)c.Attribute("class") == "glyph-arc");
        return new
        {
            skillset = css[1]["family-".Length..],
            state = css[2] switch { "is-achieved" => "achieved", "is-available" => "available", "is-progress" => "inProgress", "is-first" => "firstRep", _ => "locked" },
            isReference = css.Contains("is-ref"),
            x = (int)rect.Attribute("x")!,
            y = (int)rect.Attribute("y")!,
            href = (string)a.Attribute("href")!,
            name = (string)a.Attribute("aria-label")!,
            started = level is null ? null : new { level = (int)level, arc = int.Parse(((string)arc!.Attribute("stroke-dasharray")!).Split(' ')[0], CultureInfo.InvariantCulture) },
            lines = a.Elements(Svg + "text").Where(t => t != level).Select(t => new
            {
                text = t.Value,
                kind = (string?)t.Attribute("class") is { Length: > 0 } kind ? kind : "name",
                y = (double)t.Attribute("y")!,
            }),
        };
    }
}
