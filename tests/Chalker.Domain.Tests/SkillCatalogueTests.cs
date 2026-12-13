namespace Chalker.Domain.Tests;

// #29, ADR 0007: the tree file, its checks and the states.
public class SkillCatalogueTests
{
    private static readonly SkillCatalogue Committed = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "seed", "skills.json")));

    [Fact]
    public void The_committed_tree_has_the_signed_off_families_and_totals()
    {
        Assert.Equal(34, Committed.All.Count);
        Assert.Equal(
            [("pulling", 12), ("pushing", 5), ("handstand", 7), ("core", 3), ("legs", 2), ("rope", 5)],
            Committed.Families.Select(f => (f.Key, f.Skills.Count)));
        Assert.Equal(30, Committed.All.Sum(s => s.Requires.Count));
    }

    [Fact]
    public void A_new_athlete_has_exactly_seven_available_skills_and_27_locked()
    {
        var states = Committed.All.ToLookup(s => SkillCatalogue.StateOf(s, new HashSet<string>()), s => s.Name);

        Assert.Equal(
            ["Ring row", "Push-up", "Wall walk", "Box knee raise", "Air squat", "Single-under", "Rope climb"],
            states[SkillState.Available]);
        Assert.Equal(27, states[SkillState.Locked].Count());
    }

    [Fact]
    public void A_skill_with_two_prerequisites_is_available_only_with_both()
    {
        var skill = Committed.Get("ring-muscle-up");

        Assert.Equal(SkillState.Locked, SkillCatalogue.StateOf(skill, new HashSet<string> { "ring-dip" }));
        Assert.Equal(SkillState.Available, SkillCatalogue.StateOf(skill, new HashSet<string> { "ring-dip", "chest-to-bar-pull-up" }));
        Assert.Equal(SkillState.Achieved, SkillCatalogue.StateOf(skill, new HashSet<string> { "ring-muscle-up" }));
    }

    [Theory]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["a"] }""", "cycle")]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["b"] }, { "key": "b", "name": "B", "requires": ["a"] }""", "cycle")]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["missing"] }""", "unknown prerequisite 'missing'")]
    [InlineData("""{ "key": "a", "name": "A" }, { "key": "a", "name": "B" }""", "listed twice")]
    [InlineData("""{ "key": "Not A Slug", "name": "A" }""", "lower-case slug")]
    [InlineData("""{ "key": "a", "name": " " }""", "name is required")]
    public void A_tree_that_breaks_a_rule_is_refused(string skills, string problem)
    {
        var error = Assert.Throws<InvalidCatalogueException>(
            () => SkillCatalogue.Parse($$"""{ "families": [ { "key": "f", "skills": [ {{skills}} ] } ] }"""));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }
}
