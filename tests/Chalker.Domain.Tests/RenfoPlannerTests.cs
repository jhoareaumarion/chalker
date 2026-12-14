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
        List<Skill[]> perSkillset = [.. Skills.Skillsets.SelectMany(f => f.Skills.SelectMany((a, i) =>
            f.Skills.Skip(i + 1).Select(b => new[] { a, b }).Prepend([a])))];
        var choices = perSkillset.Concat(perSkillset.SelectMany(a => perSkillset
            .Where(b => string.CompareOrdinal(a[0].Skillset, b[0].Skillset) < 0)
            .Select(b => a.Concat(b).ToArray())));

        foreach (var chosen in choices)
        {
            var proposal = RenfoPlanner.For(chosen, Movements);
            var listed = proposal.Movements.ToList();
            var label = string.Join(", ", chosen.Select(s => s.Key));

            Assert.True(listed.Count <= RenfoPlanner.MaxMovements && listed.Distinct().Count() == listed.Count, label);
            // #351: one movement a family of variants; a skill may count the variant another chosen skill kept.
            var gestures = listed.Select(Gesture).ToList();
            Assert.True(gestures.Distinct().Count() == gestures.Count, label);
            Assert.All(chosen, skill => Assert.True(skill.SupportedBy.Any(s => gestures.Contains(Gesture(s.Movement))), label));
            Assert.True(proposal.Seconds + RenfoPlanner.WarmupSeconds <= RenfoPlanner.MaxSeconds, label);
            // #321: at most 3 parts; two movements of a same muscle are paired only when nothing else fits.
            Assert.InRange(proposal.Blocks.Count, 1, RenfoPlanner.MaxBlocks);
            Assert.All(proposal.Blocks, part =>
            {
                var block = part.Movements;
                Assert.InRange(block.Count, 1, 2);
                if (block.Count == 2 && proposal.Blocks.Count < RenfoPlanner.MaxBlocks)
                {
                    Assert.False(Principal(block[0]).Intersect(Principal(block[1])).Any(), label);
                }

                // #354: a power movement is alone in its part, with the power prescription; the power parts come first.
                Assert.All(block, name => Assert.Equal(Power(name) ? Prescription.Power : Prescription.Base, part.Prescription));
                Assert.True(block.Count == 1 || part.Prescription.Superset, label);
            });
            Assert.Equal(proposal.Blocks.OrderBy(b => b.Prescription == Prescription.Power ? 0 : 1).Select(b => b.Movements), proposal.Blocks.Select(b => b.Movements));

            // Up to 2 skills, a muscle never reaches a third part; beyond, a movement of its own per skill may make it.
            if (chosen.Length <= RenfoPlanner.MaxBlocksPerMuscle)
            {
                var perMuscle = proposal.Blocks.SelectMany(b => b.Movements.SelectMany(Principal).Distinct()).CountBy(m => m);
                Assert.All(perMuscle, m => Assert.True(m.Value <= RenfoPlanner.MaxBlocksPerMuscle, label));
            }
        }
    }

    [Fact]
    public void A_longer_rest_between_parts_counts_in_the_estimate()
    {
        Skill[] chosen = [Skills.Get("ring-row")];

        var usual = RenfoPlanner.For(chosen, Movements);
        var longer = RenfoPlanner.For(chosen, Movements, setupSeconds: 300);

        Assert.Equal(usual.Seconds + (usual.Blocks.Count * 180), longer.Seconds);
    }

    [Fact]
    public void Two_movements_of_the_same_principal_muscle_are_not_paired()
    {
        // Kipping handstand push-up: Strict press and Push press both work the delts first, so each is a part (#321).
        var proposal = RenfoPlanner.For([Skills.Get("kipping-handstand-push-up")], Movements);

        Assert.Equal(["Strict press", "Push press"], proposal.Movements);
        Assert.Equal([1, 1], proposal.Blocks.Select(b => b.Movements.Count));
    }

    // #351: Bench press, DB Bench press and Incline bench press are one family.
    [Fact]
    public void Push_up_alone_gives_Bench_press()
    {
        var proposal = RenfoPlanner.For([Skills.Get("push-up")], Movements);

        Assert.Equal(["Bench press"], proposal.Movements);
    }

    // #351: DB Strict press and KB Strict press are variants of Strict press, which comes first in the list.
    [Fact]
    public void Strict_handstand_push_up_alone_gives_Strict_press_and_Push_press()
    {
        var proposal = RenfoPlanner.For([Skills.Get("strict-handstand-push-up")], Movements);

        Assert.Equal(["Strict press", "Push press"], proposal.Movements);
    }

    // #351: the variant of the first chosen skill is the one of the proposal, and the other skill counts it as its own.
    [Fact]
    public void Two_skills_that_list_two_variants_of_a_family_share_the_first_one()
    {
        // Wall walk lists Strict press, Handstand walk DB Strict press.
        var proposal = RenfoPlanner.For([Skills.Get("wall-walk"), Skills.Get("handstand-walk")], Movements);

        Assert.Contains("Strict press", proposal.Movements);
        Assert.DoesNotContain("DB Strict press", proposal.Movements);
    }

    [Fact]
    public void A_drawn_movement_is_first_a_variant_then_from_the_chosen_skills_then_from_the_same_principal_muscle()
    {
        Skill[] chosen = [Skills.Get("ring-row")];
        string[] session = ["DB Row", "Bicep curl"];

        // #351: the other variants of the family first, one after the other.
        var variants = RenfoPlanner.Alternatives("DB Row", chosen, Skills, Movements, session, []);
        Assert.Equal(["Barbell row", "KB Row", "Pendlay row"], variants.Names.Order(StringComparer.Ordinal));
        var last = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row", "Bicep curl"], ["DB Row", "Pendlay row"]);
        Assert.Equal(["KB Row"], last.Names);

        // Then as before: the chosen skills, here none left, then any skill's that share a principal muscle.
        string[] rows = ["DB Row", "Pendlay row", "Barbell row"];
        var similar = RenfoPlanner.Alternatives("KB Row", chosen, Skills, Movements, ["KB Row", "Bicep curl"], rows);
        Assert.False(similar.Restarted);
        Assert.NotEmpty(similar.Names);
        Assert.All(similar.Names, name =>
        {
            Assert.NotEqual(Gesture("KB Row"), Gesture(name));
            Assert.True(Principal(name).Intersect(Principal("KB Row")).Any(), name);
        });

        var over = RenfoPlanner.Alternatives("KB Row", chosen, Skills, Movements, ["KB Row", "Bicep curl"], [.. similar.Names, .. rows]);
        Assert.True(over.Restarted);
        Assert.Equal(rows.Order(StringComparer.Ordinal), over.Names.Order(StringComparer.Ordinal));
    }

    // #351
    [Fact]
    public void A_drawn_movement_is_never_of_a_family_already_in_the_session()
    {
        // Kipping handstand push-up: Strict press, DB Strict press, KB Strict press, Push press.
        Skill[] chosen = [Skills.Get("kipping-handstand-push-up")];

        var own = RenfoPlanner.Alternatives("Push press", chosen, Skills, Movements, ["Strict press", "Push press"], []);

        Assert.NotEmpty(own.Names);
        Assert.DoesNotContain(own.Names, name => Gesture(name) == Gesture("Strict press"));

        // A movement alone in its family has no variant: the chosen skills come first.
        var alone = RenfoPlanner.Alternatives("Bicep curl", [Skills.Get("ring-row")], Skills, Movements, ["Bicep curl"], []);
        Assert.Equal(["Barbell row", "DB Row", "KB Row", "Pendlay row"], alone.Names.Order(StringComparer.Ordinal));
    }

    // #354, ADR 0035
    [Fact]
    public void The_power_prescription_is_5_sets_of_3_reps_at_65_percent_with_2_minutes_of_rest_never_in_a_superset()
    {
        Assert.Equal(new Prescription(Sets: 5, Reps: 3, MinReps: 3, MaxReps: 3, LoadShare: 0.65m, RestSeconds: 120, SetSeconds: 30, Superset: false), Prescription.Power);
        Assert.Equal(new Prescription(Sets: 4, Reps: 12, MinReps: 12, MaxReps: 15, LoadShare: 0.65m, RestSeconds: 90, SetSeconds: 45, Superset: true), Prescription.Base);
    }

    // #354: Double-under lists Hang power clean, Standing calf raise and Push jerk.
    [Fact]
    public void A_power_movement_is_proposed_alone_with_the_power_prescription_before_the_base_parts()
    {
        var proposal = RenfoPlanner.For([Skills.Get("double-under")], Movements);

        Assert.Equal(
            [("Hang power clean", Prescription.Power), ("Push jerk", Prescription.Power), ("Standing calf raise", Prescription.Base)],
            proposal.Blocks.Select(b => (Assert.Single(b.Movements), b.Prescription)));
        // Each part with its own sets and rest: 5 sets of 30 s and 2 min, twice, then 4 sets of 45 s and 1 min 30.
        Assert.Equal((2 * (120 + (5 * (30 + 120)))) + 120 + (4 * (45 + 90)), proposal.Seconds);
    }

    // #354: the isolation mark changes nothing yet.
    [Fact]
    public void An_isolation_movement_keeps_the_base_prescription_and_its_supersets()
    {
        var proposal = RenfoPlanner.For([Skills.Get("ring-row")], Movements);

        var part = Assert.Single(proposal.Blocks);
        Assert.Equal(["DB Row", "Bicep curl"], part.Movements);
        Assert.Equal(Prescription.Base, part.Prescription);
        Assert.Equal(Prescription.Base, RenfoPlanner.PrescriptionOf(Movements.Find("bicep curl")!));
    }

    // #354: a superset keeps its sets and its rest, so the die offers it no power movement; a part alone takes them.
    [Fact]
    public void In_a_superset_a_drawn_movement_is_of_the_prescription_of_the_one_it_replaces()
    {
        // Single-under lists Standing calf raise, Push press and Back squat.
        Skill[] chosen = [Skills.Get("single-under"), Skills.Get("double-under")];

        var alone = RenfoPlanner.Alternatives("Standing calf raise", chosen, Skills, Movements, ["Standing calf raise"], []);
        var paired = RenfoPlanner.Alternatives("Standing calf raise", chosen, Skills, Movements, ["Standing calf raise"], [], superset: true);
        var similar = RenfoPlanner.Alternatives("Hang power clean", [], Skills, Movements, ["Hang power clean"], []);

        Assert.Equal(["Back squat", "Hang power clean", "Push jerk", "Push press"], alone.Names.Order(StringComparer.Ordinal));
        Assert.Equal(["Back squat", "Push press"], paired.Names.Order(StringComparer.Ordinal));
        Assert.Contains(similar.Names, name => !Power(name));
    }

    [Fact]
    public void The_skills_offered_are_the_started_then_the_available_then_the_achieved_ones()
    {
        var pulling = Skills.Skillsets.First(f => f.Key == "pulling");
        // Strict pull-up is started though its prerequisite is not achieved.
        var progress = Skills.Progress(new Dictionary<string, int> { ["ring-row"] = 10, ["strict-pull-up"] = 1 });

        var offered = RenfoPlanner.Offered(pulling, progress);

        Assert.Equal(["strict-pull-up", "box-pull-up", "ring-row"], offered.Select(s => s.Key));
    }

    // #353
    [Fact]
    public void A_skill_marked_as_having_no_Renfo_is_not_offered_and_its_skillset_offers_the_others()
    {
        var legs = Skills.Skillsets.First(f => f.Key == "legs");

        // The pistol squats are locked until Air squat is achieved: the skillset then has nothing to offer.
        Assert.Empty(RenfoPlanner.Offered(legs, Skills.Progress(new Dictionary<string, int>())));
        Assert.Equal(["box-pistol-squat"], RenfoPlanner.Offered(legs, Skills.Progress(new Dictionary<string, int> { ["air-squat"] = 20 })).Select(s => s.Key));
        Assert.Equal(["pistol-squat"], RenfoPlanner.Offered(legs, Skills.Progress(new Dictionary<string, int> { ["air-squat"] = 5, ["pistol-squat"] = 1 })).Select(s => s.Key));
    }

    // #353
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(20)]
    public void A_choice_that_holds_a_skill_marked_as_having_no_Renfo_is_refused(int level)
    {
        var progress = Skills.Progress(new Dictionary<string, int> { ["air-squat"] = level, ["pistol-squat"] = 1 });

        Assert.Null(RenfoPlanner.Choose(["air-squat"], Skills, progress));
        Assert.Null(RenfoPlanner.Choose(["air-squat", "pistol-squat"], Skills, progress));
        Assert.NotNull(RenfoPlanner.Choose(["pistol-squat"], Skills, progress));
    }

    // #353: the mark is not a rule on the movements left. Those of Push-up are all of one family.
    [Fact]
    public void Push_up_keeps_its_Renfo_of_one_movement()
    {
        var progress = Skills.Progress(new Dictionary<string, int> { ["knee-push-up"] = 10 });
        var pushUp = Skills.Get("push-up");

        Assert.Single(pushUp.SupportedBy.Select(s => Movements.Find(Movement.KeyOf(s.Movement))!.Gesture).Distinct());
        Assert.False(pushUp.NoRenfo);
        Assert.Contains(pushUp, RenfoPlanner.Offered(Skills.Skillsets.First(f => f.Key == "pushing"), progress));
        Assert.Equal(["Bench press"], RenfoPlanner.For(RenfoPlanner.Choose(["push-up"], Skills, progress)!, Movements).Movements);
    }

    // #298
    [Fact]
    public void A_movement_takes_the_first_chosen_skillset_it_works_towards()
    {
        var skillsets = RenfoPlanner.Skillsets(["push-up", "ring-row"], Skills);

        // DB Row builds towards pulling first, whatever the order of the choice.
        Assert.Equal("pulling", skillsets["db row"]);
        Assert.Contains("pushing", skillsets.Values);
        Assert.Empty(RenfoPlanner.Skillsets([], Skills));
    }

    [Theory]
    [InlineData("ring-row", true)]
    [InlineData("ring-row,hanging-knee-raise,box-knee-raise", false)]
    [InlineData("ring-row,rope-foot-lock,single-under,knee-push-up", false)]
    [InlineData("ring-row,rope-foot-lock,single-under", true)]
    [InlineData("rope-foot-lock,single-under,knee-push-up", true)]
    [InlineData("", false)]
    [InlineData("unknown", false)]
    [InlineData("ring-row,knee-push-up,air-squat", false)]
    public void One_or_two_skillsets_and_one_or_two_skills_in_each(string keys, bool accepted) =>
        Assert.Equal(accepted, RenfoPlanner.Choose(keys.Split(',', StringSplitOptions.RemoveEmptyEntries), Skills, Skills.Progress(new Dictionary<string, int>())) is not null);

    [Fact]
    public void At_most_two_skills_in_a_skillset()
    {
        var progress = Skills.Progress(new Dictionary<string, int> { ["ring-row"] = 1, ["box-pull-up"] = 1, ["kipping-pull-up"] = 1 });

        Assert.NotNull(RenfoPlanner.Choose(["ring-row", "box-pull-up"], Skills, progress));
        Assert.Null(RenfoPlanner.Choose(["ring-row", "box-pull-up", "kipping-pull-up"], Skills, progress));
    }

    [Fact]
    public void An_achieved_skill_can_be_chosen_and_a_locked_one_cannot()
    {
        var progress = Skills.Progress(new Dictionary<string, int> { ["ring-row"] = 10 });

        Assert.NotNull(RenfoPlanner.Choose(["ring-row"], Skills, progress));
        Assert.Null(RenfoPlanner.Choose(["kipping-pull-up"], Skills, progress));
    }

    [Theory]
    [InlineData(100, 65)]
    [InlineData(83, 55)]
    [InlineData(47.5, 30)]
    [InlineData(95, 60)]
    public void The_barbell_load_is_about_65_percent_of_the_1RM_in_steps_of_5_kg(double max, double load)
    {
        Assert.Equal((decimal)load, RenfoPlanner.Load((decimal)max, Prescription.Base));
        Assert.Equal((decimal)load, RenfoPlanner.Load((decimal)max, Prescription.Power));
    }

    [Theory]
    [InlineData(StandardKind.Dumbbell, 60, 15.0)] // 15.6
    [InlineData(StandardKind.Dumbbell, 31, 10.0)] // 8.06, close enough to the lightest
    [InlineData(StandardKind.Dumbbell, 30, null)] // 7.8, too light for any
    [InlineData(StandardKind.Dumbbell, 200, 22.5)] // above the heaviest
    [InlineData(StandardKind.Kettlebell, 60, 16.0)] // 15.6
    [InlineData(StandardKind.Kettlebell, 5, null)] // 1.3
    public void A_bell_load_is_the_closest_standard_one(StandardKind kind, double liftMax, double? load) =>
        Assert.Equal((decimal?)load, RenfoPlanner.BellLoad((decimal)liftMax, new BellReference("Bench press", 0.40m), kind, Prescription.Base));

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

    [Theory]
    [InlineData(100, 0.85, 55)] // 55.25
    [InlineData(80, 0.85, 45)] // 44.2
    [InlineData(20, 0.85, 20)] // 11.05: never under the empty bar
    public void A_barbell_movement_takes_a_share_of_its_lift(double liftMax, double share, double load) =>
        Assert.Equal((decimal)load, RenfoPlanner.BarbellLoad((decimal)liftMax, (decimal)share, Prescription.Base));

    // #352: the shares the owner approved as a start, those of Barbell row and of DB Goblet squat.
    [Fact]
    public void Pendlay_row_and_DB_Cyclist_goblet_squat_get_a_load_from_a_lift()
    {
        Assert.Equal(RenfoPlanner.BarbellReferences["Barbell row"], RenfoPlanner.BarbellReferences["Pendlay row"]);
        Assert.Equal(("Bench press", 0.85m), RenfoPlanner.BarbellReferences["Pendlay row"]);
        Assert.Equal(new BellReference("Front squat", 0.40m), RenfoPlanner.BellReferences["DB Cyclist goblet squat"]);
    }

    [Fact]
    public void Every_barbell_movement_a_skill_depends_on_has_a_reference_lift_unless_held()
    {
        var proposable = Skills.All.SelectMany(s => s.SupportedBy)
            .Select(s => Movements.Find(Movement.KeyOf(s.Movement))!)
            .Where(m => !m.IsLift && !RenfoPlanner.IsHeld(m) && m.Implements is { } i && i.Contains("barbell"))
            .Select(m => m.Name)
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(proposable, RenfoPlanner.BarbellReferences.Keys.Order(StringComparer.Ordinal));
        Assert.All(RenfoPlanner.BarbellReferences.Values, r => Assert.True(Movements.Find(Movement.KeyOf(r.Lift))!.IsLift));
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

    private static bool Power(string name) => Movements.Find(Movement.KeyOf(name))!.Power;

    private static string Gesture(string name) => Movements.Find(Movement.KeyOf(name))!.Gesture;

    private static IReadOnlyList<string> Principal(string name) => Movements.Find(Movement.KeyOf(name))!.Muscles.Principal;
}
