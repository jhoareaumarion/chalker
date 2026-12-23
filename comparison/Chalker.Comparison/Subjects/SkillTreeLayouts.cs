using System.Reflection;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Where the tree draws each skill, and what is wrong with a tree that cannot be drawn: <see cref="SkillTreeLayout"/>.</summary>
internal sealed class SkillTreeLayouts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("The tree of the app", MadeUp.Skills.Skillsets);
        yield return Of("A chain, a fork and a row lower than the rank",
            Set("a", Skill("a1"), Skill("a2", 1, null, "a1"), Skill("a3", 0, null, "a1"), Skill("a4", 0, 5, "a2", "a3"), Skill("a5", 1, 1, "a4")));
        yield return Of("Links to another skillset, in the nearest free column",
            Set("a", Skill("a1", 1), Skill("a2", 1, null, "a1"), Skill("a3", 0, null, "a1")),
            Set("b", Skill("b1", 1, 1, "a1"), Skill("b2", 2, 2, "a1", "a2", "a3", "b1"), Skill("b3", 0, 3, "b1", "a3")));
        yield return Of("A reference above the first row", Set("a", Skill("a1")), Set("b", Skill("b1", 0, null, "a1")));
        yield return Of("Out of the columns", Set("a", Skill("a1", 3), Skill("a2", -1)));
        yield return Of("Two skills in a place", Set("a", Skill("a1"), Skill("a2"), Skill("a3"), Skill("a4", 0, null, "a1"), Skill("a5", 0, null, "a1")));
        yield return Of("More references than columns",
            Set("a", Skill("a1"), Skill("a2", 1), Skill("a3", 2), Skill("a4", 0, 1), Skill("a5", 1, 1)),
            Set("b", Skill("b1", 1, 1, "a1", "a2", "a3", "a4")));
        yield return Of("A follower drawn above another prerequisite",
            Set("a", Skill("a1"), Skill("a2", 1, 3)), Set("b", Skill("b1", 0, 9, "a1", "a2")));
    }

    private static Case Of(string name, params IReadOnlyList<Skillset> skillsets)
    {
        // Built and checked as SkillCatalogue.Parse does: it would refuse the trees with a problem.
        var catalogue = (SkillCatalogue)Activator.CreateInstance(typeof(SkillCatalogue), BindingFlags.Instance | BindingFlags.NonPublic, null, [skillsets], null)!;
        var problems = typeof(SkillTreeLayout).GetMethod("Problems", BindingFlags.Static | BindingFlags.NonPublic)!;
        return new(name, new { skillsets }, () => new
        {
            drawings = skillsets.Select(f => SkillTreeLayout.Skillset(catalogue, f.Key)).Select(d => new
            {
                nodes = d.Nodes.Select(n => new { n.Skill.Key, n.Column, n.Row, n.IsReference }),
                d.Links,
            }),
            ranks = SkillTreeLayout.Ranks(catalogue),
            problems = problems.Invoke(null, [catalogue]),
        });
    }

    private static Skillset Set(string key, params Skill[] skills) => new(key, [.. skills.Select(s => s with { Skillset = key })]);

    private static Skill Skill(string key, int column = 0, int? row = null, params string[] requires) => new(key, key, "", requires, column, row);
}
