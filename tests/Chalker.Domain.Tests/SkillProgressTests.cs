namespace Chalker.Domain.Tests;

// #1006, ADR 0064 section 4: the next skill of the tile « Skills » follows the athlete's order of the skillsets.
public class SkillProgressTests
{
    private static readonly SkillCatalogue Catalogue = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(SkillCatalogueTests.RepositoryRoot(), "seed", "skills.json")));

    private static Skill? Next(Dictionary<string, int> levels, params string[] first)
    {
        var order = first.Select(k => Catalogue.Skillsets.Single(f => f.Key == k)).Concat(Catalogue.Skillsets.Where(f => !first.Contains(f.Key)));
        return new SkillProgress(Catalogue, levels).Next(order);
    }

    [Fact]
    public void Without_a_started_skill_the_first_available_one_of_the_first_skillset_in_tree_order()
    {
        Assert.Equal("ring-row", Next([])!.Key);
        Assert.Equal("single-under", Next([], "rope")!.Key);
    }

    [Fact]
    public void The_started_skill_closest_to_its_goal_comes_first_then_tree_order_on_a_tie()
    {
        // Box pull-up 3/8, single-leg box pull-up 4/6.
        Assert.Equal("single-leg-box-pull-up", Next(new() { ["ring-row"] = 10, ["box-pull-up"] = 3, ["single-leg-box-pull-up"] = 4 })!.Key);
        // 4/8 and 3/6.
        Assert.Equal("box-pull-up", Next(new() { ["ring-row"] = 10, ["box-pull-up"] = 4, ["single-leg-box-pull-up"] = 3 })!.Key);
        // A started skill comes before an available one of its skillset.
        Assert.Equal("double-under", Next(new() { ["double-under"] = 1 }, "rope")!.Key);
    }

    [Fact]
    public void A_complete_skillset_is_skipped()
    {
        var legs = Catalogue.Skillsets.Single(f => f.Key == "legs").Skills.ToDictionary(s => s.Key, s => s.Full);

        Assert.Equal("ring-row", Next(legs, "legs")!.Key);
    }

    [Fact]
    public void With_every_skill_achieved_there_is_none()
    {
        Assert.Null(Next(Catalogue.All.ToDictionary(s => s.Key, s => s.Full)));
    }
}
