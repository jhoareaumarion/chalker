namespace Chalker.Domain.Tests;

// #204: the Renfo proposed for chosen skills.
public class RenfoPlannerTests
{
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static readonly SkillCatalogue Skills = SkillCatalogue.Parse(
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "skills.json")), Movements);

    private static readonly HashSet<string> None = [];

    [Fact]
    public void Every_possible_choice_gives_a_proposal_within_the_rules()
    {
        List<Skill[]> perFamily = [.. Skills.Families.SelectMany(f => f.Skills.SelectMany((a, i) =>
            f.Skills.Skip(i + 1).Select(b => new[] { a, b }).Prepend([a])))];
        var choices = perFamily.Concat(perFamily.SelectMany(a => perFamily
            .Where(b => string.CompareOrdinal(a[0].Family, b[0].Family) < 0)
            .Select(b => a.Concat(b).ToArray())));

        foreach (var chosen in choices)
        {
            var proposal = RenfoPlanner.For(chosen, Movements);
            var listed = proposal.Movements.ToList();
            var label = string.Join(", ", chosen.Select(s => s.Key));

            Assert.True(listed.Count <= RenfoPlanner.MaxMovements && listed.Distinct().Count() == listed.Count, label);
            Assert.All(chosen, skill => Assert.True(skill.SupportedBy.Any(s => listed.Contains(s.Movement, StringComparer.OrdinalIgnoreCase)), label));
            Assert.True(proposal.Seconds + RenfoPlanner.WarmupSeconds <= RenfoPlanner.MaxSeconds, label);
            Assert.All(proposal.Blocks, block =>
            {
                Assert.InRange(block.Count, 1, 2);
                if (block.Count == 2)
                {
                    Assert.False(Principal(block[0]).Intersect(Principal(block[1])).Any(), label);
                }
            });
        }
    }

    [Fact]
    public void Two_movements_of_the_same_principal_muscle_are_not_paired()
    {
        // Ring row: DB Row, Barbell row and KB Row all work the lats first.
        var proposal = RenfoPlanner.For([Skills.Get("ring-row")], Movements);

        Assert.Equal(["Barbell row", "Bicep curl", "DB Row", "KB Row"], proposal.Movements.Order(StringComparer.Ordinal));
        Assert.Equal([2, 1, 1], proposal.Blocks.Select(b => b.Count));
    }

    [Fact]
    public void A_drawn_movement_comes_from_the_chosen_skills_then_from_the_same_principal_muscle()
    {
        Skill[] chosen = [Skills.Get("ring-row")];

        var own = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row", "DB Row"], []);
        Assert.Equal(["Bicep curl", "KB Row"], own.Names.Order(StringComparer.Ordinal));

        string[] all = ["Barbell row", "DB Row", "KB Row", "Bicep curl"];
        var similar = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, all, []);
        Assert.NotEmpty(similar.Names);
        Assert.All(similar.Names, name =>
        {
            Assert.DoesNotContain(name, all);
            Assert.True(Principal(name).Intersect(Principal("Barbell row")).Any(), name);
        });

        var again = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row", "DB Row"], ["Bicep curl"]);
        Assert.Equal(["KB Row"], again.Names);
        var over = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row"], [.. similar.Names, .. all]);
        Assert.True(over.Restarted);
        Assert.NotEmpty(over.Names);
    }

    [Fact]
    public void The_skills_offered_are_those_not_achieved_the_started_then_the_available_ones_first()
    {
        var pulling = Skills.Families.First(f => f.Key == "pulling");
        var progress = Skills.Progress(new Dictionary<string, int> { ["ring-row"] = 10, ["strict-pull-up"] = 1 });

        var offered = RenfoPlanner.Offered(pulling, progress);

        Assert.Equal(11, offered.Count);
        Assert.Equal(["strict-pull-up", "box-pull-up"], offered.Take(2).Select(s => s.Key));
        Assert.DoesNotContain(offered, s => s.Key == "ring-row");
        Assert.All(offered.Skip(2), s => Assert.Equal(SkillState.Locked, progress.StateOf(s)));
    }

    [Theory]
    [InlineData("ring-row", true)]
    [InlineData("ring-row,box-pull-up,push-up,bar-dip", true)]
    [InlineData("", false)]
    [InlineData("unknown", false)]
    [InlineData("ring-row,box-pull-up,kipping-pull-up", false)]
    [InlineData("ring-row,push-up,air-squat", false)]
    public void One_or_two_families_and_one_or_two_skills_in_each(string keys, bool accepted) =>
        Assert.Equal(accepted, RenfoPlanner.Choose(keys.Split(',', StringSplitOptions.RemoveEmptyEntries), Skills, None) is not null);

    [Fact]
    public void An_achieved_skill_cannot_be_chosen() =>
        Assert.Null(RenfoPlanner.Choose(["ring-row"], Skills, new HashSet<string> { "ring-row" }));

    [Theory]
    [InlineData(100, 65)]
    [InlineData(83, 55)]
    [InlineData(47.5, 30)]
    [InlineData(95, 60)]
    public void The_barbell_load_is_about_65_percent_of_the_1RM_in_steps_of_5_kg(double max, double load) =>
        Assert.Equal((decimal)load, RenfoPlanner.Load((decimal)max));

    [Theory]
    [InlineData(StandardKind.Dumbbell, 60, 15.0)] // 15.6
    [InlineData(StandardKind.Dumbbell, 31, 10.0)] // 8.06, close enough to the lightest
    [InlineData(StandardKind.Dumbbell, 30, null)] // 7.8, too light for any
    [InlineData(StandardKind.Dumbbell, 200, 22.5)] // above the heaviest
    [InlineData(StandardKind.Kettlebell, 60, 16.0)] // 15.6
    [InlineData(StandardKind.Kettlebell, 5, null)] // 1.3
    public void A_bell_load_is_the_closest_standard_one(StandardKind kind, double liftMax, double? load) =>
        Assert.Equal((decimal?)load, RenfoPlanner.BellLoad((decimal)liftMax, new BellReference("Bench press", 0.40m), kind));

    [Fact]
    public void Every_bell_movement_a_skill_depends_on_has_a_reference_lift_or_none_on_purpose()
    {
        var proposable = Skills.All.SelectMany(s => s.SupportedBy)
            .Select(s => Movements.Find(Movement.KeyOf(s.Movement))!)
            .Where(m => m.Implements is { } i && (i.Contains("dumbbell") || i.Contains("kettlebell")))
            .Select(m => m.Name)
            .Distinct()
            .Order(StringComparer.Ordinal);
        // No load data to start them from.
        string[] withoutLoad = ["DB Prone overhead raise", "KB Bottom-up press"];

        Assert.Equal(proposable, RenfoPlanner.BellReferences.Keys.Concat(withoutLoad).Order(StringComparer.Ordinal));
        Assert.All(RenfoPlanner.BellReferences.Values, r => Assert.True(Movements.Find(Movement.KeyOf(r.Lift))!.IsLift));
    }

    [Fact]
    public void A_plan_is_dated_today_or_later_and_has_no_scored_part()
    {
        var today = new DateTime(2026, 12, 13);
        var renfo = new PartFields(PartType.Accessory, "Renfo");
        var amrap = new PartFields(PartType.Amrap, "Cindy", DurationMinutes: "20", Rounds: "3");

        Assert.True(SessionInput.Validate(today.AddDays(3), null, [renfo], today, planned: true).Value!.Planned);
        Assert.False(SessionInput.Validate(today, null, [renfo], today).Value!.Planned);
        Assert.Equal([SessionError.DateInPast], SessionInput.Validate(today.AddDays(-1), null, [renfo], today, planned: true).Errors.Select(e => e.Code));
        Assert.Equal([SessionError.PlanScoredType], SessionInput.Validate(today, null, [amrap], today, planned: true).Errors.Select(e => e.Code));
    }

    private static IReadOnlyList<string> Principal(string name) => Movements.Find(Movement.KeyOf(name))!.Muscles.Principal;
}
