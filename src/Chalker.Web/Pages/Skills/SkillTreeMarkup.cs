using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// The skill tree as inline SVG with links (#41, architecture rule 12, ADR 0023). Sizes are SVG user units;
/// colours come from <c>chalker.css</c> through the classes. In the declaration mode of the first arrival (#446, ADR
/// 0044) a node is a submit button of the form around the drawing, and a reference opens that skillset's step 1.
/// </summary>
internal sealed partial class SkillTreeMarkup(SkillCatalogue catalogue, SkillProgress progress, IStringLocalizer<Resources.Skills> text, bool declare = false)
{
    /// <summary>The page of step 1, where a reference node leads in the declaration mode.</summary>
    public const string DeclarePath = "/start/skills";

    private const int NodeWidth = 98;
    private const int NodeHeight = 108;
    private const int ColumnPitch = NodeWidth + 5;
    private const int RowPitch = NodeHeight + 32;

    /// <summary>The width of one skillset: it never scrolls sideways on a phone.</summary>
    private const int SkillsetWidth = 320;

    private const int HeaderHeight = 64;
    private const int SkillsetMinWidth = 144;
    private const int SkillsetGap = 30;

    private sealed record Box(SkillNode Node, int X, int Y);

    public IHtmlContent Skillset(string skillset)
    {
        var drawing = SkillTreeLayout.Skillset(catalogue, skillset);
        var columns = drawing.Nodes.Max(n => n.Column) + 1;
        var left = ((SkillsetWidth - (columns * ColumnPitch - (ColumnPitch - NodeWidth))) / 2) + 2;
        var boxes = drawing.Nodes.Select(n => new Box(n, left + n.Column * ColumnPitch, 8 + n.Row * RowPitch)).ToList();
        var height = boxes.Max(b => b.Y) + NodeHeight + 8;
        var title = text["Tree.SkillsetTitle", text[$"Skillset.{skillset}"].Value].Value;
        return Svg(SkillsetWidth, height, title, "", boxes, drawing.Links);
    }

    public IHtmlContent All()
    {
        var ranks = SkillTreeLayout.Ranks(catalogue);
        var boxes = new List<Box>();
        var headers = new StringBuilder();
        var x = 16;
        foreach (var skillset in catalogue.Skillsets)
        {
            var columns = skillset.Skills.Max(s => s.Column) + 1;
            var used = columns * ColumnPitch - (ColumnPitch - NodeWidth);
            var width = Math.Max(used, SkillsetMinWidth);
            boxes.AddRange(skillset.Skills.Select(s => new Box(new SkillNode(s, s.Column, ranks[s.Key]), x + (width - used) / 2 + s.Column * ColumnPitch, HeaderHeight + ranks[s.Key] * RowPitch)));
            var count = text["Tree.Count", skillset.Skills.Count(s => progress.Achieved.Contains(s.Key)), skillset.Skills.Count].Value;
            headers.Append(CultureInfo.InvariantCulture, $"<g id=\"fam-{skillset.Key}\" class=\"family-{skillset.Key}\"><text class=\"fam-label\" x=\"{x}\" y=\"22\">{Encode(text[$"Skillset.{skillset.Key}"].Value)}</text><text class=\"fam-count\" x=\"{x}\" y=\"42\">{Encode(count)}</text><line class=\"fam-rule\" x1=\"{x}\" y1=\"52\" x2=\"{x + width}\" y2=\"52\"/></g>\n");
            x += width + SkillsetGap;
        }

        var links = catalogue.All.SelectMany(s => s.Requires.Select(r => new SkillLink(r, s.Key))).ToList();
        var height = boxes.Max(b => b.Y) + NodeHeight + 8;
        return Svg(x - SkillsetGap + 16, height, text["Tree.AllTitle", catalogue.All.Count].Value, headers.ToString(), boxes, links);
    }

    private HtmlString Svg(int width, int height, string title, string headers, IReadOnlyList<Box> boxes, IReadOnlyList<SkillLink> links)
    {
        var byKey = boxes.ToDictionary(b => b.Node.Skill.Key);
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg class=\"tree\" xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" aria-labelledby=\"tree-title\">\n");
        svg.Append(CultureInfo.InvariantCulture, $"<title id=\"tree-title\">{Encode(title)}</title>\n{headers}<g aria-hidden=\"true\">\n");
        foreach (var link in links)
        {
            var (from, to) = (byKey[link.From], byKey[link.To]);
            var (childX, childY) = (to.X + NodeWidth / 2, to.Y);
            var pending = progress.Achieved.Contains(link.From) ? "" : " is-pending";
            svg.Append(CultureInfo.InvariantCulture, $"<path class=\"edge{pending}\" d=\"{Route(from, to, boxes)}\"/><polygon class=\"arrow{pending}\" points=\"{childX - 6},{childY - 6} {childX + 6},{childY - 6} {childX},{childY}\"/>\n");
        }

        svg.Append("</g>\n");
        foreach (var box in boxes)
        {
            Node(svg, box);
        }

        return new HtmlString(svg.Append("</svg>").ToString());
    }

    /// <summary>
    /// Down from the easier skill to the harder one. A column with a node in the way is avoided: the line turns
    /// right under the easier skill, or goes round by the gutter on its left.
    /// </summary>
    private static string Route(Box from, Box to, IReadOnlyList<Box> boxes)
    {
        var (x1, y1) = (from.X + NodeWidth / 2, from.Y + NodeHeight);
        var (x2, y2) = (to.X + NodeWidth / 2, to.Y);
        bool Clear(int left) => !boxes.Any(b => b.X == left && b.Y > from.Y && b.Y < to.Y);
        var path = x1 == x2 && Clear(from.X) ? $"V{y2 - 6}"
            : x1 != x2 && Clear(from.X) ? $"V{y2 - 16} H{x2} V{y2 - 6}"
            : x1 != x2 && Clear(to.X) ? $"V{y1 + 16} H{x2} V{y2 - 6}"
            : $"V{y1 + 8} H{from.X - 6} V{y2 - 16} H{x2} V{y2 - 6}";
        return string.Create(CultureInfo.InvariantCulture, $"M{x1} {y1} {path}");
    }

    private void Node(StringBuilder svg, Box box)
    {
        var (node, x, y) = box;
        var skill = node.Skill;
        var state = progress.StateOf(skill);
        var level = progress.LevelOf(skill);
        var centre = x + NodeWidth / 2;
        var label = $"{skill.Name} : {text.State(skill, state)}";
        if (state is SkillState.FirstRep or SkillState.InProgress)
        {
            label = $"{label}, {text["Tree.LevelOf", level!.Value, text.Set(skill, skill.Full)].Value}";
        }

        var href = $"/skills/{skill.Key}";
        var lines = Wrap(skill.Name);
        // The line under the name: the goal, or for a reference the skillset it belongs to.
        var (note, noteClass) = skill.Goal is { } goal ? (text.Short(goal), "goal") : (null, "");
        if (node.IsReference)
        {
            href = declare ? $"{DeclarePath}/{skill.Skillset}" : $"/skills/tree/{skill.Skillset}";
            label = text["Tree.Reference", label, text[$"Skillset.{skill.Skillset}"].Value].Value;
            (note, noteClass) = ($"→ {text[$"Tree.Short.{skill.Skillset}"].Value}", "ref");
        }
        else if (skill.Goal is { } target && state is not (SkillState.FirstRep or SkillState.InProgress))
        {
            label = $"{label}, {text.Long(target)}";
        }

        var css = $"node family-{skill.Skillset} {SkillLook.Of(state).Css}{(node.IsReference ? " is-ref" : "")}";
        var button = declare && !node.IsReference;
        svg.Append(button
            ? string.Create(CultureInfo.InvariantCulture, $"<g class=\"{css}\"><g aria-hidden=\"true\"><rect x=\"{x}\" y=\"{y}\" width=\"{NodeWidth}\" height=\"{NodeHeight}\" rx=\"10\"/>")
            : string.Create(CultureInfo.InvariantCulture, $"<a class=\"{css}\" href=\"{href}\" aria-label=\"{Encode(label)}\"><rect x=\"{x}\" y=\"{y}\" width=\"{NodeWidth}\" height=\"{NodeHeight}\" rx=\"10\"/>"));
        Glyph(svg, skill, state, level, centre, y + 18);
        var total = lines.Count + (note is null ? 0 : 1);
        var baseline = y + 69 - (total - 1) * 15 / 2.0;
        foreach (var line in lines)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{centre}\" y=\"{baseline}\" text-anchor=\"middle\">{Encode(line)}</text>");
            baseline += 15;
        }

        if (note is not null)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<text class=\"{noteClass}\" x=\"{centre}\" y=\"{baseline}\" text-anchor=\"middle\">{Encode(note)}</text>");
        }

        // The button covers the node: the drawing under it shows the state, the button is what is focused and announced.
        svg.Append(button
            ? string.Create(CultureInfo.InvariantCulture, $"</g><foreignObject x=\"{x}\" y=\"{y}\" width=\"{NodeWidth}\" height=\"{NodeHeight}\"><button type=\"submit\" id=\"n-{skill.Key}\" name=\"skill\" value=\"{skill.Key}\" aria-label=\"{Encode(label)}\"></button></foreignObject></g>\n")
            : "</a>\n");
    }

    /// <summary>A started skill writes its best set, in a ring filled by the rank of that level.</summary>
    private static void Glyph(StringBuilder svg, Skill skill, SkillState state, int? level, int x, int y) => svg.Append(state switch
    {
        SkillState.Achieved => string.Create(CultureInfo.InvariantCulture, $"<circle class=\"glyph-bg\" cx=\"{x}\" cy=\"{y}\" r=\"11\"/><path class=\"glyph\" d=\"M{x - 5} {y + 0.5}l3.5 3.5 6.5 -7\"/>"),
        SkillState.FirstRep or SkillState.InProgress => string.Create(CultureInfo.InvariantCulture, $"<circle class=\"glyph-bg\" cx=\"{x}\" cy=\"{y}\" r=\"10\"/><circle class=\"glyph-arc\" cx=\"{x}\" cy=\"{y}\" r=\"10\" pathLength=\"100\" stroke-dasharray=\"{skill.Levels.Count(l => l <= level) * 100 / skill.Levels.Count} 100\" transform=\"rotate(-90 {x} {y})\"/><text class=\"lv-glyph\" x=\"{x}\" y=\"{y + 4}\" text-anchor=\"middle\">{level}</text>"),
        SkillState.Available => string.Create(CultureInfo.InvariantCulture, $"<circle class=\"glyph-bg\" cx=\"{x}\" cy=\"{y}\" r=\"10\"/><circle class=\"glyph-dot\" cx=\"{x}\" cy=\"{y}\" r=\"3.5\"/>"),
        _ => string.Create(CultureInfo.InvariantCulture, $"<rect class=\"glyph\" x=\"{x - 7}\" y=\"{y - 1}\" width=\"14\" height=\"10\" rx=\"2\"/><path class=\"glyph\" d=\"M{x - 4} {y - 1}v-3a4 4 0 0 1 8 0v3\"/>"),
    });

    /// <summary>Lines of at most 12 characters, cut at spaces and after hyphens; a longer word stays whole.</summary>
    internal static IReadOnlyList<string> Wrap(string name)
    {
        var lines = new List<string>();
        foreach (var word in Words().Matches(name).Select(m => m.Value))
        {
            if (lines.Count > 0 && (lines[^1] + word).TrimEnd().Length <= 12)
            {
                lines[^1] += word;
            }
            else
            {
                lines.Add(word);
            }
        }

        return [.. lines.Select(l => l.TrimEnd())];
    }

    private static string Encode(string value) => HtmlEncoder.Default.Encode(value);

    [GeneratedRegex(@"[^ -]+(-(?=\S))? ?|-")]
    private static partial Regex Words();
}
