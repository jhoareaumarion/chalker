using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #446, ADR 0044: one tap marks a skill with its missing prerequisites, or removes it with its achieved dependants.
public class SkillDeclarationTests
{
    // Two skillsets. In "f": a, then b, then c. In "g": x, then d, which needs c (of "f") and x. e needs b.
    private static readonly SkillCatalogue Catalogue = SkillCatalogue.Parse("""
        { "skillsets": [
            { "key": "f", "skills": [
                { "key": "a", "name": "A", "goal": { "amount": 5, "unit": "reps" }, "levels": [1, 3, 5] },
                { "key": "b", "name": "B", "requires": ["a"] },
                { "key": "c", "name": "C", "requires": ["b"] },
                { "key": "e", "name": "E", "requires": ["b"], "place": { "column": 1 }, "goal": { "amount": 3, "unit": "reps" }, "levels": [1, 3] } ] },
            { "key": "g", "skills": [
                { "key": "x", "name": "X" },
                { "key": "d", "name": "D", "requires": ["c", "x"] } ] } ] }
        """);

    [Fact]
    public void A_locked_skill_is_marked_with_every_prerequisite_in_any_skillset()
    {
        var marked = SkillDeclaration.ToMark(Catalogue, Progress(), "d");

        Assert.Equal(["a", "b", "c", "d", "x"], marked.Select(s => s.Key).Order(StringComparer.Ordinal));
        Assert.Equal("d", marked[0].Key);
    }

    [Fact]
    public void Prerequisites_already_achieved_are_left_as_they_are_and_a_started_one_is_marked()
    {
        var marked = SkillDeclaration.ToMark(Catalogue, Progress(("a", 3), ("b", 1), ("x", 1)), "c");

        // a is started (3 of 5): it is marked; b and x are achieved: they are not.
        Assert.Equal(["a", "c"], marked.Select(s => s.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_started_skill_tapped_is_marked()
    {
        var marked = SkillDeclaration.ToMark(Catalogue, Progress(("a", 5), ("b", 1), ("e", 1)), "e");

        Assert.Equal(["e"], marked.Select(s => s.Key));
    }

    [Fact]
    public void An_achieved_skill_marks_nothing()
    {
        Assert.Empty(SkillDeclaration.ToMark(Catalogue, Progress(("a", 5)), "a"));
    }

    [Fact]
    public void Removing_a_skill_removes_every_achieved_skill_that_depends_on_it_in_any_skillset()
    {
        var removed = SkillDeclaration.ToRemove(Catalogue, Progress(("a", 5), ("b", 1), ("c", 1), ("x", 1), ("d", 1)), "b");

        Assert.Equal(["b", "c", "d"], removed.Select(s => s.Key).Order(StringComparer.Ordinal));
        Assert.Equal("b", removed[0].Key);
    }

    [Fact]
    public void A_started_dependant_keeps_its_level_and_what_follows_it_is_not_reached()
    {
        // e is started (1 of 3): it stays.
        var removed = SkillDeclaration.ToRemove(Catalogue, Progress(("a", 5), ("b", 1), ("e", 1)), "a");

        Assert.Equal(["a", "b"], removed.Select(s => s.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_skill_that_is_not_achieved_removes_nothing()
    {
        Assert.Empty(SkillDeclaration.ToRemove(Catalogue, Progress(("a", 3)), "a"));
    }

    private static SkillProgress Progress(params (string Key, int Level)[] levels) =>
        Catalogue.Progress(levels.ToDictionary(l => l.Key, l => l.Level));
}
