namespace Chalker.Domain.Tests;

// #29, ADR 0007: the tree file, its checks and the states.
public class SkillCatalogueTests
{
    private static readonly SkillCatalogue Committed = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "seed", "skills.json")));

    [Fact]
    public void The_committed_tree_has_the_signed_off_skillsets_and_totals()
    {
        Assert.Equal(67, Committed.All.Count);
        Assert.Equal(
            [("pulling", 13), ("pushing", 7), ("inversion", 14), ("core", 11), ("legs", 4), ("rope", 10), ("cardio", 8)],
            Committed.Skillsets.Select(f => (f.Key, f.Skills.Count)));
        Assert.Equal(70, Committed.All.Sum(s => s.Requires.Count));
    }

    [Fact]
    public void Every_skill_has_at_least_three_supporting_movements_of_the_movement_file()
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

        var catalogue = SkillCatalogue.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "seed", "skills.json")), movements);

        Assert.All(catalogue.All, s => Assert.True(s.SupportedBy.Count >= 3, s.Key));
    }

    // #351, ADR 0035: no limit on the movements of a skill; the order of the list is the order of priority.
    [Fact]
    public void A_skill_can_list_more_than_four_movements_and_keeps_their_order()
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
        string[] names = ["DB Row", "Barbell row", "KB Row", "Bicep curl", "DB Pullover", "Farmer carry"];
        var supports = string.Join(", ", names.Select(n => $$"""{ "movement": "{{n}}", "level": "support", "evidence": "inference" }"""));

        var catalogue = SkillCatalogue.Parse($$"""{ "skillsets": [ { "key": "f", "skills": [ { "key": "a", "name": "A", "noRenfo": true, "supportedBy": [ {{supports}} ] } ] } ] }""", movements);

        Assert.Equal(names, catalogue.Get("a").SupportedBy.Select(s => s.Movement));
    }

    // #360
    [Fact]
    public void Every_skill_with_a_Renfo_lists_regressions_that_are_movements_and_has_a_movement_of_its_name()
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

        Assert.All(Committed.All.Where(s => !s.NoRenfo), skill =>
        {
            Assert.NotEmpty(skill.Regressions);
            Assert.All(skill.Regressions, r => Assert.NotNull(movements.Find(Movement.KeyOf(r.Movement))));
            Assert.NotNull(movements.OfSkill(skill));
        });
        Assert.Empty(Committed.Get("air-squat").Regressions);
    }

    // #360: regressions are not supports.
    [Fact]
    public void A_regression_is_not_among_the_movements_that_support_the_skill()
    {
        var kipping = Committed.Get("kipping-pull-up");

        Assert.Equal(["Kip swing", "Single-leg box pull-up"], kipping.Regressions.Select(r => r.Movement));
        Assert.DoesNotContain(kipping.Regressions, r => kipping.SupportedBy.Any(s => s.Movement == r.Movement));
        Assert.Equal(new SkillRegression("Ring row", SupportEvidence.Inference, "more-upright"), Committed.Get("ring-row").Regressions.Single());
    }

    [Theory]
    [InlineData("""{ "key": "a", "name": "A", "regressions": [ { "movement": "Nothing", "evidence": "inference" } ] }""", "unknown regression")]
    [InlineData("""{ "key": "a", "name": "A", "regressions": [ { "movement": "Push-up", "evidence": "inference" }, { "movement": "Push-up", "evidence": "emg" } ] }""", "listed twice")]
    [InlineData("""{ "key": "a", "name": "A", "regressions": [ { "movement": "Push-up", "evidence": "inference", "instruction": "Not a slug" } ] }""", "lower-case slug")]
    [InlineData("""{ "key": "a", "name": "A" }""", "lists its regressions")]
    public void A_regression_that_does_not_hold_is_refused(string skill, string problem)
    {
        var movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

        var error = Assert.Throws<InvalidCatalogueException>(() => SkillCatalogue.Parse($$"""{ "skillsets": [ { "key": "f", "skills": [ {{skill}} ] } ] }""", movements));

        Assert.Contains(error.Errors, p => p.Contains(problem, StringComparison.Ordinal));
    }

    // #352: Pendlay row comes just before Barbell row, for the four skills that already listed Barbell row.
    [Theory]
    [InlineData("ring-row", SupportLevel.Principal)]
    [InlineData("box-chest-to-bar-pull-up", SupportLevel.Secondary)]
    [InlineData("single-leg-box-chest-to-bar-pull-up", SupportLevel.Secondary)]
    [InlineData("chest-to-bar-pull-up", SupportLevel.Secondary)]
    public void Pendlay_row_supports_the_skills_of_Barbell_row_just_before_it(string key, SupportLevel level)
    {
        var supports = Committed.Get(key).SupportedBy;
        var pendlay = supports.Index().Single(s => s.Item.Movement == "Pendlay row");

        Assert.Equal(new SkillSupport("Pendlay row", level, SupportEvidence.Inference), pendlay.Item);
        Assert.Equal("Barbell row", supports[pendlay.Index + 1].Movement);
        Assert.Equal("DB Row", supports[0].Movement);
    }

    // #352: without a barbell row, strength would change nothing for these skills.
    [Theory]
    [InlineData("box-pull-up")]
    [InlineData("single-leg-box-pull-up")]
    [InlineData("kipping-pull-up")]
    [InlineData("strict-pull-up")]
    [InlineData("box-muscle-up")]
    [InlineData("single-leg-box-muscle-up")]
    [InlineData("bar-muscle-up")]
    [InlineData("butterfly-pull-up")]
    [InlineData("ring-muscle-up")]
    [InlineData("strict-ring-muscle-up")]
    [InlineData("rope-climb")]
    [InlineData("legless-rope-climb")]
    public void The_other_skills_of_DB_Row_list_Pendlay_row_then_Barbell_row_right_after_it_at_its_level(string key)
    {
        var supports = Committed.Get(key).SupportedBy;
        var row = supports.Index().Single(s => s.Item.Movement == "DB Row");

        Assert.Equal(new SkillSupport("Pendlay row", row.Item.Level, SupportEvidence.Inference), supports[row.Index + 1]);
        Assert.Equal(new SkillSupport("Barbell row", row.Item.Level, SupportEvidence.Inference), supports[row.Index + 2]);
    }

    // #352
    [Fact]
    public void The_two_added_variants_support_no_other_skill()
    {
        Assert.Equal(18, Committed.All.Count(s => s.SupportedBy.Any(x => x.Movement == "DB Row")));
        Assert.Equal(18, Committed.All.Count(s => s.SupportedBy.Any(x => x.Movement == "Pendlay row")));
        Assert.Equal(18, Committed.All.Count(s => s.SupportedBy.Any(x => x.Movement == "Barbell row")));
        var cyclist = Assert.Single(Committed.All, s => s.SupportedBy.Any(x => x.Movement == "DB Cyclist goblet squat"));
        Assert.Equal("pistol-squat", cyclist.Key);
        Assert.Contains(new SkillSupport("DB Cyclist goblet squat", SupportLevel.Secondary, SupportEvidence.Inference), cyclist.SupportedBy);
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
            () => SkillCatalogue.Parse($$"""{ "skillsets": [ { "key": "f", "skills": [ { "key": "a", "name": "A", "supportedBy": [ {{supports}} ] } ] } ] }""", movements));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_athlete_can_start_only_the_skills_without_a_prerequisite()
    {
        var nothing = Progress();
        var states = Committed.All.ToLookup(nothing.StateOf, s => s.Name);

        Assert.Equal(
            ["Ring row", "Knee push-up", "Half wall walk", "Box knee raise", "Hollow hold", "Arch hold", "Hip extension", "Air squat", "Single-under", "Lay-to-stand rope pull", "Rope foot lock", "Burpee", "Box step-up"],
            states[SkillState.Available]);
        Assert.Equal(54, states[SkillState.Locked].Count());
    }

    // #353: the mark changes nothing in the tree.
    [Fact]
    public void Air_squat_alone_has_no_Renfo_and_still_unlocks_Pistol_squat()
    {
        Assert.Equal(["air-squat"], Committed.All.Where(s => s.NoRenfo).Select(s => s.Key));
        Assert.Equal(["box-pistol-squat", "walking-lunge", "box-jump"], Committed.LeadsTo("air-squat").Select(s => s.Key));

        var box = Committed.Get("box-pistol-squat");
        var pistol = Committed.Get("pistol-squat");
        Assert.Equal(SkillState.Available, Progress().StateOf(Committed.Get("air-squat")));
        Assert.Equal(SkillState.Locked, Progress(("air-squat", 15)).StateOf(box));
        Assert.Equal(SkillState.Achieved, Progress(("air-squat", 20)).StateOf(Committed.Get("air-squat")));
        Assert.Equal(SkillState.Available, Progress(("air-squat", 20)).StateOf(box));
        Assert.Equal(SkillState.Available, Progress(("air-squat", 20), ("box-pistol-squat", 5)).StateOf(Committed.Get("assisted-pistol-squat")));
        Assert.Equal(SkillState.Available, Progress(("assisted-pistol-squat", 5)).StateOf(pistol));
    }

    [Fact]
    public void A_skill_is_marked_as_having_no_Renfo_only_when_the_file_says_so()
    {
        var catalogue = SkillCatalogue.Parse("""{ "skillsets": [ { "key": "f", "skills": [ { "key": "a", "name": "A", "noRenfo": true }, { "key": "b", "name": "B", "requires": ["a"] } ] } ] }""");

        Assert.True(catalogue.Get("a").NoRenfo);
        Assert.False(catalogue.Get("b").NoRenfo);
    }

    [Fact]
    public void A_skill_with_two_prerequisites_is_available_only_with_both()
    {
        var skill = Committed.Get("ring-muscle-up");

        Assert.Equal(SkillState.Locked, Progress(("ring-dip", 5)).StateOf(skill));
        Assert.Equal(SkillState.Available, Progress(("ring-dip", 5), ("chest-to-bar-pull-up", 5)).StateOf(skill));
        Assert.Equal(SkillState.Achieved, Progress(("ring-muscle-up", 2)).StateOf(skill));
    }

    [Fact]
    public void My_level_is_the_top_of_each_branch_I_climbed()
    {
        var achieved = new HashSet<string> { "ring-row", "box-pull-up", "kipping-pull-up", "single-leg-box-pull-up", "box-chest-to-bar-pull-up", "push-up", "wall-walk" };

        Assert.Equal(["Kipping pull-up", "Box chest-to-bar pull-up", "Push-up", "Wall walk"], Committed.Level(achieved).Select(s => s.Name));
        Assert.Empty(Committed.Level(new HashSet<string>()));
    }

    [Fact]
    public void A_follower_in_another_skillset_moves_my_level_past_its_prerequisite()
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
            () => SkillCatalogue.Parse($$"""{ "skillsets": [ { "key": "f", "skills": [ {{skills}} ] } ] }"""));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_committed_skill_has_a_goal()
    {
        Assert.All(Committed.All, s => Assert.NotNull(s.Goal));
        Assert.Equal(new SkillGoal(30, SkillGoalUnit.Seconds), Committed.Get("wall-handstand-hold").Goal);
    }

    [Fact]
    public void Each_skillset_fits_three_columns_with_every_link_going_down()
    {
        foreach (var skillset in Committed.Skillsets)
        {
            var drawing = SkillTreeLayout.Skillset(Committed, skillset.Key);
            var rows = drawing.Nodes.ToDictionary(n => n.Skill.Key, n => n.Row);

            Assert.All(drawing.Nodes, n => Assert.InRange(n.Column, 0, SkillTreeLayout.MaxColumns - 1));
            Assert.Equal(drawing.Nodes.Count, drawing.Nodes.Select(n => (n.Column, n.Row)).Distinct().Count());
            Assert.All(drawing.Links, l => Assert.True(rows[l.From] < rows[l.To], $"{l.From} is not above {l.To}"));
        }
    }

    [Fact]
    public void In_the_whole_tree_every_link_goes_down_also_across_skillsets()
    {
        var ranks = SkillTreeLayout.Ranks(Committed);

        Assert.All(Committed.All, s => Assert.All(s.Requires, r => Assert.True(ranks[r] < ranks[s.Key], $"{r} is not above {s.Key}")));
    }

    [Fact]
    public void A_link_to_another_skillset_is_drawn_in_both_with_a_reference()
    {
        static IEnumerable<string> References(string skillset) =>
            SkillTreeLayout.Skillset(Committed, skillset).Nodes.Where(n => n.IsReference).Select(n => n.Skill.Key).Order();

        Assert.Equal(["bar-dip", "kip-swing", "legless-rope-climb", "ring-muscle-up", "strict-ring-muscle-up"], References("pulling"));
        Assert.Equal(["bar-muscle-up", "chest-to-bar-pull-up", "pike-push-up", "strict-chest-to-bar-pull-up"], References("pushing"));
    }

    [Theory]
    [InlineData("""{ "key": "a", "name": "A" }, { "key": "b", "name": "B" }""", "place is taken")]
    [InlineData("""{ "key": "a", "name": "A", "place": { "column": 3 } }""", "does not fit")]
    public void A_drawing_that_does_not_fit_is_refused(string skills, string problem)
    {
        var error = Assert.Throws<InvalidCatalogueException>(
            () => SkillCatalogue.Parse($$"""{ "skillsets": [ { "key": "f", "skills": [ {{skills}} ] } ] }"""));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ring-row", "1,3,5,8,10")]
    [InlineData("box-pull-up,box-pike-push-up,hanging-knee-raise", "1,3,5,8")]
    [InlineData("single-leg-box-pull-up,box-chest-to-bar-pull-up", "1,2,4,6")]
    [InlineData("kipping-pull-up,single-leg-box-chest-to-bar-pull-up,chest-to-bar-pull-up,box-muscle-up,bar-dip,ring-dip,kipping-handstand-push-up,handstand-walk,toes-to-bar,knees-to-elbows", "1,2,3,5")]
    [InlineData("strict-pull-up,single-leg-box-muscle-up,strict-chest-to-bar-pull-up,wall-walk,strict-handstand-push-up,deficit-handstand-push-up,chest-to-wall-handstand-push-up,pistol-squat,triple-under,rope-foot-lock", "1,2,3")]
    [InlineData("bar-muscle-up,ring-muscle-up,rope-climb", "1,2")]
    [InlineData("butterfly-pull-up,push-up,knee-push-up,pike-push-up,box-knee-raise,kip-swing,v-up,hip-extension,ghd-sit-up,crossover-single-under", "1,3,5,10")]
    [InlineData("strict-ring-muscle-up,freestanding-handstand-push-up,ring-handstand-push-up,handstand-pirouette,legless-rope-climb,pegboard", "1")]
    [InlineData("ring-support-hold", "3,5,10")]
    [InlineData("wall-handstand-hold", "5,10,20,30")]
    [InlineData("freestanding-handstand", "2,3,5,10")]
    [InlineData("hollow-hold,arch-hold", "10,20,30")]
    [InlineData("l-sit", "3,5,10,15")]
    [InlineData("air-squat", "1,5,10,15,20")]
    [InlineData("half-wall-walk,assisted-pistol-squat,box-pistol-squat,double-under-crossover,rope-pull-to-stand", "1,3,5")]
    [InlineData("single-under", "1,5,10,25,50")]
    [InlineData("double-under", "1,3,5,10,20")]
    [InlineData("burpee,burpee-over-the-bar,burpee-broad-jump,box-jump,box-jump-over,burpee-box-jump-over", "1,5,10")]
    [InlineData("box-step-up,walking-lunge", "1,5,10,20")]
    public void The_committed_skills_have_the_signed_off_levels(string keys, string levels)
    {
        var expected = levels.Split(',').Select(l => int.Parse(l, System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.All(keys.Split(','), key => Assert.Equal(expected, Committed.Get(key).Levels));
    }

    [Theory]
    [InlineData("[]", "strictly increasing")]
    [InlineData("[0, 5]", "strictly increasing")]
    [InlineData("[1, 3, 3, 5]", "strictly increasing")]
    [InlineData("[3, 1, 5]", "strictly increasing")]
    [InlineData("[1, 3]", "last level is the amount of the goal")]
    [InlineData("[1, 5, 8]", "last level is the amount of the goal")]
    public void Levels_that_break_a_rule_are_refused(string levels, string problem)
    {
        var error = Assert.Throws<InvalidCatalogueException>(() => SkillCatalogue.Parse(
            $$"""{ "skillsets": [ { "key": "f", "skills": [ { "key": "a", "name": "A", "goal": { "amount": 5, "unit": "reps" }, "levels": {{levels}} } ] } ] }"""));

        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ring-row", 1, SkillState.FirstRep)]
    [InlineData("ring-row", 3, SkillState.InProgress)]
    [InlineData("ring-row", 10, SkillState.Achieved)]
    [InlineData("bar-muscle-up", 1, SkillState.FirstRep)]
    [InlineData("bar-muscle-up", 2, SkillState.Achieved)]
    [InlineData("legless-rope-climb", 1, SkillState.Achieved)]
    [InlineData("wall-handstand-hold", 5, SkillState.FirstRep)]
    // A stored level above the goal, such as the default of the column, is a full unlock.
    [InlineData("ring-row", int.MaxValue, SkillState.Achieved)]
    public void A_level_says_the_state_even_on_a_skill_whose_prerequisites_are_missing(string key, int level, SkillState state) =>
        Assert.Equal(state, Progress((key, level)).StateOf(Committed.Get(key)));

    [Fact]
    public void A_level_below_the_goal_unlocks_nothing()
    {
        var progress = Progress(("ring-row", 8), ("no-longer-in-the-tree", 3));

        Assert.Equal(SkillState.Locked, progress.StateOf(Committed.Get("box-pull-up")));
        Assert.Equal(["ring-row"], progress.Started);
        Assert.Empty(progress.Achieved);
    }

    private static SkillProgress Progress(params (string Key, int Level)[] levels) =>
        Committed.Progress(levels.ToDictionary(l => l.Key, l => l.Level));

    internal static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }
}
