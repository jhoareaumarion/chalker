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
            [("pulling", 12), ("pushing", 5), ("inversion", 7), ("core", 3), ("legs", 2), ("rope", 5)],
            Committed.Families.Select(f => (f.Key, f.Skills.Count)));
        Assert.Equal(30, Committed.All.Sum(s => s.Requires.Count));
    }

    [Fact]
    public void Every_skill_has_three_or_four_supporting_movements_of_the_movement_file()
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

        var catalogue = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "seed", "skills.json")), movements);

        Assert.All(catalogue.All, s => Assert.InRange(s.SupportedBy.Count, 3, SkillCatalogue.MaxSupports));
    }

    [Theory]
    [InlineData("""{ "movement": "No such movement", "level": "support", "evidence": "inference" }""", "unknown movement")]
    [InlineData("""{ "movement": "Rest", "level": "support", "evidence": "inference" }""", "unknown movement")]
    [InlineData("""{ "movement": "Bench press", "level": "support", "evidence": "inference" }, { "movement": "bench press", "level": "support", "evidence": "inference" }""", "listed twice")]
    [InlineData("""{ "movement": "Bench press", "level": "huge", "evidence": "inference" }""", "not valid")]
    public void A_supporting_movement_that_breaks_a_rule_is_refused(string supports, string problem)
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

        var error = Assert.Throws<InvalidCatalogueException>(
            () => SkillCatalogue.Parse($$"""{ "families": [ { "key": "f", "skills": [ { "key": "a", "name": "A", "supportedBy": [ {{supports}} ] } ] } ] }""", movements));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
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

    [Fact]
    public void My_level_is_the_top_of_each_branch_I_climbed()
    {
        var achieved = new HashSet<string> { "ring-row", "box-pull-up", "kipping-pull-up", "single-leg-box-pull-up", "box-chest-to-bar-pull-up", "push-up", "wall-walk" };

        Assert.Equal(["Kipping pull-up", "Box chest-to-bar pull-up", "Push-up", "Wall walk"], Committed.Level(achieved).Select(s => s.Name));
        Assert.Empty(Committed.Level(new HashSet<string>()));
    }

    [Fact]
    public void A_follower_in_another_family_moves_my_level_past_its_prerequisite()
    {
        var achieved = new HashSet<string> { "chest-to-bar-pull-up", "ring-muscle-up" };

        Assert.Equal(["Ring muscle-up"], Committed.Level(achieved).Select(s => s.Name));
    }

    [Theory]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["a"] }""", "cycle")]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["b"] }, { "key": "b", "name": "B", "requires": ["a"] }""", "cycle")]
    [InlineData("""{ "key": "a", "name": "A", "requires": ["missing"] }""", "unknown prerequisite 'missing'")]
    [InlineData("""{ "key": "a", "name": "A" }, { "key": "a", "name": "B" }""", "listed twice")]
    [InlineData("""{ "key": "Not A Slug", "name": "A" }""", "lower-case slug")]
    [InlineData("""{ "key": "a", "name": " " }""", "name is required")]
    [InlineData("""{ "key": "a", "name": "A", "goal": { "amount": 0, "unit": "reps" } }""", "at least 1")]
    [InlineData("""{ "key": "a", "name": "A", "goal": { "amount": 1, "unit": "laps" } }""", "not valid")]
    public void A_tree_that_breaks_a_rule_is_refused(string skills, string problem)
    {
        var error = Assert.Throws<InvalidCatalogueException>(
            () => SkillCatalogue.Parse($$"""{ "families": [ { "key": "f", "skills": [ {{skills}} ] } ] }"""));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_committed_skill_has_a_goal()
    {
        Assert.All(Committed.All, s => Assert.NotNull(s.Goal));
        Assert.Equal(new SkillGoal(30, SkillGoalUnit.Seconds), Committed.Get("wall-handstand-hold").Goal);
    }

    [Fact]
    public void Each_family_fits_three_columns_with_every_link_going_down()
    {
        foreach (var family in Committed.Families)
        {
            var drawing = SkillTreeLayout.Family(Committed, family.Key);
            var rows = drawing.Nodes.ToDictionary(n => n.Skill.Key, n => n.Row);

            Assert.All(drawing.Nodes, n => Assert.InRange(n.Column, 0, SkillTreeLayout.MaxColumns - 1));
            Assert.Equal(drawing.Nodes.Count, drawing.Nodes.Select(n => (n.Column, n.Row)).Distinct().Count());
            Assert.All(drawing.Links, l => Assert.True(rows[l.From] < rows[l.To], $"{l.From} is not above {l.To}"));
        }
    }

    [Fact]
    public void In_the_whole_tree_every_link_goes_down_also_across_families()
    {
        var ranks = SkillTreeLayout.Ranks(Committed);

        Assert.All(Committed.All, s => Assert.All(s.Requires, r => Assert.True(ranks[r] < ranks[s.Key], $"{r} is not above {s.Key}")));
    }

    [Fact]
    public void A_link_to_another_family_is_drawn_in_both_with_a_reference()
    {
        Assert.Equal("ring-muscle-up", Assert.Single(SkillTreeLayout.Family(Committed, "pulling").Nodes, n => n.IsReference).Skill.Key);
        Assert.Equal("chest-to-bar-pull-up", Assert.Single(SkillTreeLayout.Family(Committed, "pushing").Nodes, n => n.IsReference).Skill.Key);
    }

    [Theory]
    [InlineData("""{ "key": "a", "name": "A" }, { "key": "b", "name": "B" }""", "place is taken")]
    [InlineData("""{ "key": "a", "name": "A", "place": { "column": 3 } }""", "does not fit")]
    public void A_drawing_that_does_not_fit_is_refused(string skills, string problem)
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
