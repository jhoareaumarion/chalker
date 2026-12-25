namespace Chalker.Domain.Tests;

// #313, ADR 0034: a Renfo proposed for an area only holds movements that can be done there.
public class RenfoPlannerAreaTests
{
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static readonly string SeedDirectory = Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!;

    private static readonly SkillCatalogue Skills = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(SeedDirectory, "skills.json")), Movements);

    private static readonly PlaceCatalogue Places = PlaceCatalogue.Parse(File.ReadAllText(Path.Combine(SeedDirectory, "places.json")));

    /// <summary>A 1RM of 100 kg on every lift: the base prescription proposes 65 kg, the strength one 85 kg.</summary>
    private static readonly Dictionary<string, decimal> Maxes = Movements.All.Where(m => m.IsLift).ToDictionary(m => Movement.KeyOf(m.Name), _ => 100m);

    private static AreaFilter At(string key) => new(Places.FindArea(key)!, (m, p) => m.IsLift ? RenfoPlanner.Load(100m, p) : null);

    private static SeedMovement Seed(string name) => Movements.Find(Movement.KeyOf(name))!;

    [Fact]
    public void The_floor_changes_nothing()
    {
        foreach (var skill in Skills.All)
        {
            var types = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Strength };
            Assert.Equal(
                RenfoPlanner.For([skill], Movements, types: types, maxes: Maxes).Movements,
                RenfoPlanner.For([skill], Movements, types: types, maxes: Maxes, at: At("mvp-floor")).Movements);
        }
    }

    [Theory]
    [InlineData("home")]
    [InlineData("mvp-mezzanine")]
    public void A_proposal_only_holds_movements_the_area_allows(string area)
    {
        var at = At(area);
        foreach (var skill in Skills.All.Where(s => !s.NoRenfo))
        {
            foreach (var type in new[] { RenfoType.Base, RenfoType.Strength })
            {
                var types = new Dictionary<string, RenfoType> { [skill.Key] = type };
                var proposal = RenfoPlanner.For([skill], Movements, types: types, maxes: Maxes, at: at);
                Assert.All(proposal.Movements, name => Assert.True(
                    at.Allows(Seed(name), RenfoPlanner.PrescriptionOf(Seed(name), type, Maxes)), $"{area}, {skill.Key}, {type}: {name}"));
            }
        }
    }

    [Fact]
    public void A_lift_over_the_limit_of_the_mezzanine_is_left_out_not_lightened()
    {
        var skill = Skills.All.First(s => s.SupportedBy.Any(x => Seed(x.Movement).IsLift) && s.SupportedBy.Any(x => !Seed(x.Movement).IsLift && Places.FindArea("mvp-mezzanine")!.Allows(Seed(x.Movement))));
        var strength = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Strength };
        var base_ = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Base };
        var lifts = skill.SupportedBy.Where(x => Seed(x.Movement).IsLift).Select(x => x.Movement).ToList();

        // 65 kg in base and 85 kg in strength are both over 60 kg.
        Assert.Empty(RenfoPlanner.For([skill], Movements, types: base_, maxes: Maxes, at: At("mvp-mezzanine")).Movements.Intersect(lifts));
        Assert.Empty(RenfoPlanner.For([skill], Movements, types: strength, maxes: Maxes, at: At("mvp-mezzanine")).Movements.Intersect(lifts));
        Assert.NotEmpty(RenfoPlanner.For([skill], Movements, types: base_, maxes: Maxes, at: At("mvp-floor")).Movements.Intersect(lifts));
    }

    [Fact]
    public void A_lift_light_enough_stays_on_the_mezzanine()
    {
        var light = new AreaFilter(Places.FindArea("mvp-mezzanine")!, (m, _) => m.IsLift ? 60m : null);
        var skill = Skills.All.First(s => s.SupportedBy.Any(x => Seed(x.Movement).IsLift));
        var lifts = skill.SupportedBy.Where(x => Seed(x.Movement).IsLift && !Seed(x.Movement).Drop).Select(x => x.Movement);
        Assert.NotEmpty(RenfoPlanner.For([skill], Movements, maxes: Maxes, at: light).Movements.Intersect(lifts));
    }

    [Fact]
    public void Nothing_is_proposed_when_nothing_can_be_done()
    {
        var skill = Skills.Get("rope-foot-lock");
        Assert.Empty(skill.Fallbacks);
        Assert.Empty(RenfoPlanner.For([skill], Movements, maxes: Maxes, at: At("home")).Blocks);
    }

    [Fact]
    public void A_movement_drawn_again_is_one_the_area_allows()
    {
        var at = At("mvp-mezzanine");
        var chosen = Skills.All.Where(s => s.Key is "bar-muscle-up" or "air-squat").ToList();
        var proposal = RenfoPlanner.For(chosen, Movements, maxes: Maxes, at: at);
        foreach (var current in proposal.Movements)
        {
            var (names, _) = RenfoPlanner.Alternatives(current, chosen, Skills, Movements, proposal.Movements, [], maxes: Maxes, at: at);
            Assert.All(names, name => Assert.True(at.Allows(Seed(name), RenfoPlanner.PrescriptionOf(Seed(name), RenfoType.Base, Maxes)), name));
        }
    }

    [Fact]
    public void The_warm_up_only_holds_movements_the_area_allows()
    {
        var muscles = Movements.All.SelectMany(m => m.Muscles.Principal).Distinct().ToList();
        foreach (var key in new[] { "home", "mvp-mezzanine" })
        {
            var area = Places.FindArea(key)!;
            var names = WarmupMovements.For(muscles, Movements, area);
            Assert.NotEmpty(names);
            Assert.All(names, name => Assert.True(area.Allows(Seed(name)), $"{key}: {name}"));
        }

        Assert.Contains("Ring row", WarmupMovements.For(muscles, Movements));
        Assert.DoesNotContain("Ring row", WarmupMovements.For(muscles, Movements, Places.FindArea("home")));
    }

    // #314
    [Fact]
    public void Every_skill_has_a_movement_that_can_be_done_at_home()
    {
        var home = Places.FindArea("home")!;
        var without = Skills.All.Where(s => !s.NoRenfo && !s.SupportedBy.Concat(s.Fallbacks).Any(x => home.Allows(Seed(x.Movement)))).Select(s => s.Key);

        // Known gap: these skills are not in the list the owner approved on 2026-12-14, so they have no fallback yet (#314).
        // Remove a key here once the owner has signed off its fallbacks.
        Assert.Equal(
            ["strict-chest-to-bar-pull-up", "ring-handstand-push-up", "rope-pull-to-stand", "rope-foot-lock", "pegboard", "box-step-up", "box-jump", "box-jump-over"],
            without);
    }

    [Fact]
    public void A_fallback_is_proposed_only_where_no_normal_movement_can_be_done()
    {
        var skill = Skills.Get("strict-pull-up");
        Assert.NotEmpty(skill.Fallbacks);

        var home = RenfoPlanner.For([skill], Movements, maxes: Maxes, at: At("home")).Movements.ToList();
        Assert.NotEmpty(home);
        Assert.All(home, name => Assert.Contains(skill.Fallbacks, x => x.Movement == name));

        var floor = RenfoPlanner.For([skill], Movements, maxes: Maxes, at: At("mvp-floor")).Movements.ToList();
        Assert.All(floor, name => Assert.DoesNotContain(skill.Fallbacks, x => x.Movement == name));
        Assert.DoesNotContain(skill.Fallbacks, x => RenfoPlanner.For([skill], Movements, maxes: Maxes).Movements.Contains(x.Movement));
    }

    [Fact]
    public void A_fallback_never_completes_a_short_session()
    {
        // Air squat has a Renfo of its own nowhere, so use a skill with normal movements the mezzanine allows.
        var skill = Skills.All.First(s => !s.NoRenfo && s.Fallbacks.Count > 0 && s.SupportedBy.Any(x => Places.FindArea("mvp-mezzanine")!.Allows(Seed(x.Movement))));
        var proposed = RenfoPlanner.For([skill], Movements, maxes: Maxes, at: At("mvp-mezzanine")).Movements;
        Assert.DoesNotContain(proposed, name => skill.Fallbacks.Any(x => x.Movement == name));
    }

    [Fact]
    public void A_fallback_movement_takes_the_type_of_its_skill_and_draws_from_its_skillset()
    {
        var skill = Skills.Get("strict-pull-up");
        var name = skill.Fallbacks[0].Movement;
        Assert.Equal(RenfoType.Base, RenfoPlanner.TypeOf(name, [skill], new Dictionary<string, RenfoType>()));
        Assert.Equal(skill.Skillset, RenfoPlanner.Skillsets([skill.Key], Skills, Movements)[Movement.KeyOf(name)]);
    }
}
