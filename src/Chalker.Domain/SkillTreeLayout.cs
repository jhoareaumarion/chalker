namespace Chalker.Domain;

/// <summary>A skill at a cell of a drawing. A reference is a skill of another skillset, drawn to carry a link.</summary>
public sealed record SkillNode(Skill Skill, int Column, int Row, bool IsReference = false);

/// <summary>A line from a skill to one that comes after it, both by key.</summary>
public sealed record SkillLink(string From, string To);

public sealed record SkillDrawing(IReadOnlyList<SkillNode> Nodes, IReadOnlyList<SkillLink> Links);

/// <summary>Where the tree draws each skill (#41, ADR 0023): easier above harder.</summary>
public static class SkillTreeLayout
{
    /// <summary>The columns a phone fits.</summary>
    public const int MaxColumns = 3;

    /// <summary>One skillset, with the skills of other skillsets it links to as references.</summary>
    public static SkillDrawing Skillset(SkillCatalogue catalogue, string skillset)
    {
        var members = catalogue.Skillsets.Single(f => f.Key == skillset).Skills;
        var rows = Rows(catalogue, members, s => s.Skillset == skillset);
        var nodes = members.Select(s => new SkillNode(s, s.Column, rows[s.Key])).ToList();
        var links = new List<SkillLink>();
        foreach (var skill in members)
        {
            foreach (var key in skill.Requires)
            {
                Reference(catalogue.Get(key), skill, -1);
                links.Add(new SkillLink(key, skill.Key));
            }

            foreach (var next in catalogue.LeadsTo(skill.Key).Where(n => n.Skillset != skillset))
            {
                Reference(next, skill, 1);
                links.Add(new SkillLink(skill.Key, next.Key));
            }
        }

        return new SkillDrawing(nodes, links);

        // A row above (a prerequisite) or below (a follower) the member, in the free column nearest to it.
        void Reference(Skill other, Skill member, int offset)
        {
            if (other.Skillset == skillset || nodes.Any(n => n.Skill.Key == other.Key))
            {
                return;
            }

            var row = rows[member.Key] + offset;
            var column = Enumerable.Range(0, MaxColumns + 1)
                .Where(c => !nodes.Any(n => n.Row == row && n.Column == c))
                .OrderBy(c => Math.Abs(c - member.Column))
                .ThenBy(c => c)
                .First();
            nodes.Add(new SkillNode(other, column, row, IsReference: true));
        }
    }

    /// <summary>The row of every skill in the drawing of all skillsets, where a link across skillsets also goes down.</summary>
    public static IReadOnlyDictionary<string, int> Ranks(SkillCatalogue catalogue) => Rows(catalogue, catalogue.All, _ => true);

    internal static IEnumerable<string> Problems(SkillCatalogue catalogue)
    {
        foreach (var skillset in catalogue.Skillsets)
        {
            var drawing = Skillset(catalogue, skillset.Key);
            var rows = drawing.Nodes.ToDictionary(n => n.Skill.Key, n => n.Row);
            foreach (var node in drawing.Nodes.Where(n => n.Column is < 0 or >= MaxColumns || n.Row < 0))
            {
                yield return $"'{node.Skill.Key}': it does not fit the {MaxColumns} columns of skillset '{skillset.Key}'.";
            }

            foreach (var cell in drawing.Nodes.GroupBy(n => (n.Column, n.Row)).Where(c => c.Count() > 1))
            {
                yield return $"'{cell.Last().Skill.Key}': the place is taken by '{cell.First().Skill.Key}'.";
            }

            foreach (var link in drawing.Links.Where(l => rows[l.From] >= rows[l.To]))
            {
                yield return $"'{link.To}': it is not below its prerequisite '{link.From}'.";
            }
        }
    }

    /// <summary>The longest chain of counted prerequisites above each skill, or its own lower row.</summary>
    private static Dictionary<string, int> Rows(SkillCatalogue catalogue, IEnumerable<Skill> skills, Func<Skill, bool> counted)
    {
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);

        int Row(Skill skill)
        {
            if (!rows.TryGetValue(skill.Key, out var row))
            {
                var below = skill.Requires.Select(catalogue.Get).Where(counted).Select(p => Row(p) + 1).DefaultIfEmpty(0).Max();
                rows[skill.Key] = row = Math.Max(below, skill.Row ?? 0);
            }

            return row;
        }

        foreach (var skill in skills)
        {
            Row(skill);
        }

        return rows;
    }
}
