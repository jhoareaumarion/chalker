namespace Chalker.Domain.Tests;

// #204: the Renfo proposed for chosen skills.
public class RenfoPlannerTests
{
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static readonly SkillCatalogue Skills = SkillCatalogue.Parse(
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "skills.json")), Movements);

    private static readonly HashSet<string> None = [];

    /// <summary>A 1RM of 100 kg on every lift: a barbell movement can take strength, most dumbbell ones would be too heavy.</summary>
    private static readonly Dictionary<string, decimal> Maxes = Movements.All.Where(m => m.IsLift).ToDictionary(m => Movement.KeyOf(m.Name), _ => 100m);

    /// <summary>The choices of three or four skills across two skillsets that are tried, each with every type.</summary>
    private const int SampledChoices = 3000;

    [Fact]
    public void The_choices_tried_give_a_proposal_within_the_rules()
    {
        // Every choice within a skillset and every pair of skills across two of them. The choices of three or four
        // skills across two skillsets grow with the fourth power of the tree (227 632 proposals, 5 minutes of CI on
        // 2026-12-15): a sample of them is drawn, always the same for the same tree.
        List<Skill[]> perSkillset = [.. Skills.Skillsets.SelectMany(f => f.Skills.SelectMany((a, i) =>
            f.Skills.Skip(i + 1).Select(b => new[] { a, b }).Prepend([a])))];
        var across = perSkillset.SelectMany(a => perSkillset
            .Where(b => string.CompareOrdinal(a[0].Skillset, b[0].Skillset) < 0)
            .Select(b => a.Concat(b).ToArray()))
            .ToLookup(chosen => chosen.Length == 2);
        var sampled = across[false].ToArray();
        new Random(355).Shuffle(sampled);
        var choices = perSkillset.Concat(across[true]).Concat(sampled.Take(SampledChoices));

        // #355: every skill in base, every skill in strength, and one skill out of two in strength.
        var cases = choices.SelectMany(chosen => new Func<int, RenfoType>[] { _ => RenfoType.Base, _ => RenfoType.Strength, i => (RenfoType)(i % 2), i => (RenfoType)((i + 1) % 2) }
            .Select(type => (Chosen: chosen, Types: chosen.Select((s, i) => (s.Key, Type: type(i))).ToDictionary(x => x.Key, x => x.Type))));

        foreach (var (chosen, types) in cases)
        {
            var proposal = RenfoPlanner.For(chosen, Movements, types: types, maxes: Maxes);
            var listed = proposal.Movements.ToList();
            var label = string.Join(", ", chosen.Select(s => $"{s.Key} {types[s.Key]}"));

            Assert.True(listed.Count <= RenfoPlanner.MaxMovements && listed.Distinct().Count() == listed.Count, label);
            // #351: one movement a family of variants; a skill may count the variant another chosen skill kept.
            var gestures = listed.Select(Gesture).ToList();
            Assert.True(gestures.Distinct().Count() == gestures.Count, label);
            Assert.All(chosen, skill => Assert.True(skill.SupportedBy.Any(s => gestures.Contains(Gesture(s.Movement))), label));
            // Three strength movements alone in their parts have nothing to spare: they keep their sets and may take a
            // minute more than the hour (owner, 2026-12-15).
            var spareless = proposal.Blocks.Count(b => b.Movements.Count == 1 && b.Prescription == Prescription.Strength) == 3;
            Assert.True(proposal.Seconds + RenfoPlanner.WarmupSeconds <= RenfoPlanner.MaxSeconds + (spareless ? 60 : 0), label);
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

                // #354: a power movement is alone in its part, with the power prescription.
                // #355: a part holds movements of its prescription only, that of the type each works for.
                Assert.All(block, name => Assert.Equal(
                    RenfoPlanner.PrescriptionOf(Movements.Find(Movement.KeyOf(name))!, RenfoPlanner.TypeOf(name, chosen, types), Maxes), part.Prescription));
                Assert.All(block, name => Assert.Equal(Power(name), part.Prescription == Prescription.Power));
                Assert.True(block.Count == 1 || part.Prescription.Superset, label);
            });

            // #355: the strength parts first, then the power parts, then the base parts.
            Prescription[] order = [Prescription.Strength, Prescription.Power, Prescription.Base];
            Assert.Equal(proposal.Blocks.OrderBy(b => Array.IndexOf(order, b.Prescription)).Select(b => b.Movements), proposal.Blocks.Select(b => b.Movements));
            // #355: the length counts each part with its own sets and rest.
            Assert.Equal(
                proposal.Blocks.Sum(b => 120 + (b.Prescription.Sets * ((b.Movements.Count * b.Prescription.SetSeconds) + b.Prescription.RestSeconds))),
                proposal.Seconds);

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
        Assert.Equal(["Barbell row", "KB Row", "Pendlay row", "Plate row", "Snatch Grip Bent over Row"], variants.Names.Order(StringComparer.Ordinal));
        var last = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row", "Bicep curl"], ["DB Row", "Pendlay row", "Plate row", "Snatch Grip Bent over Row"]);
        Assert.Equal(["KB Row"], last.Names);

        // Then as before: the chosen skills, here none left, then any skill's that share a principal muscle.
        string[] rows = ["DB Row", "Pendlay row", "Barbell row", "Plate row", "Snatch Grip Bent over Row"];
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

    // #355, ADR 0035
    [Fact]
    public void The_strength_prescription_is_5_sets_of_3_to_6_reps_at_85_percent_with_2_min_30_of_rest() =>
        Assert.Equal(new Prescription(Sets: 5, Reps: 5, MinReps: 3, MaxReps: 6, LoadShare: 0.85m, RestSeconds: 150, SetSeconds: 30, Superset: true), Prescription.Strength);

    // #355: the first rule that applies, with a 1RM of 100 kg on every lift unless told.
    [Theory]
    [InlineData("Bench press", RenfoType.Strength, 100, "strength")] // a lift with a 1RM
    [InlineData("Bench press", RenfoType.Transfer, 100, "strength")] // transfer prescribes as strength
    [InlineData("Bench press", RenfoType.Base, 100, "base")]
    [InlineData("Bench press", RenfoType.Strength, null, "base")] // no 1RM gives a load
    [InlineData("Pendlay row", RenfoType.Strength, 100, "strength")] // from its reference lift
    [InlineData("Pendlay row", RenfoType.Strength, null, "base")]
    [InlineData("DB Row", RenfoType.Strength, 100, "base")] // 85 % of 45 kg is over the 22.5 kg dumbbell
    [InlineData("DB Row", RenfoType.Strength, 58, "strength")] // 22.2 kg
    [InlineData("DB Row", RenfoType.Strength, 59, "base")] // 22.6 kg
    [InlineData("KB Row", RenfoType.Strength, 83, "strength")] // 31.7 kg, under the 32 kg kettlebell
    [InlineData("KB Row", RenfoType.Strength, 84, "base")]
    [InlineData("DB Row", RenfoType.Strength, 20, "base")] // 7.65 kg, too light for any dumbbell: no load
    [InlineData("Bicep curl", RenfoType.Strength, 50, "base")] // isolation
    [InlineData("Overhead shrug", RenfoType.Strength, 100, "base")] // isolation, on a barbell
    [InlineData("Farmer carry", RenfoType.Strength, 60, "base")] // held
    [InlineData("Overhead hold", RenfoType.Strength, 100, "base")] // held
    [InlineData("KB Bottom-up press", RenfoType.Strength, 100, "base")] // no reference lift
    [InlineData("Hang power clean", RenfoType.Strength, 100, "power")]
    [InlineData("Hang power clean", RenfoType.Base, null, "power")] // without a 1RM it keeps its sets and reps
    public void A_movement_takes_the_prescription_of_its_marks_then_of_the_type_it_works_for(string name, RenfoType type, int? max, string expected)
    {
        var maxes = max is { } kg ? Maxes.ToDictionary(m => m.Key, _ => (decimal)kg) : [];
        var prescription = RenfoPlanner.PrescriptionOf(Movements.Find(Movement.KeyOf(name))!, type, maxes);

        Assert.Equal(expected switch { "strength" => Prescription.Strength, "power" => Prescription.Power, _ => Prescription.Base }, prescription);
    }

    // #355: Ring row lists DB Row, Pendlay row, Barbell row, KB Row, then Bicep curl.
    [Fact]
    public void A_skill_in_strength_takes_the_first_variant_that_can_take_strength_and_a_skill_in_base_the_first()
    {
        Skill[] chosen = [Skills.Get("ring-row")];
        var strength = new Dictionary<string, RenfoType> { ["ring-row"] = RenfoType.Strength };

        var heavy = RenfoPlanner.For(chosen, Movements, types: strength, maxes: Maxes);
        var light = RenfoPlanner.For(chosen, Movements, types: strength, maxes: new Dictionary<string, decimal> { ["bench press"] = 50m });
        var without = RenfoPlanner.For(chosen, Movements, types: strength);
        var inBase = RenfoPlanner.For(chosen, Movements, types: new Dictionary<string, RenfoType> { ["ring-row"] = RenfoType.Base }, maxes: Maxes);

        // The dumbbell would be too light: Pendlay row in strength, alone, before Bicep curl which stays in base.
        Assert.Equal([("Pendlay row", Prescription.Strength), ("Bicep curl", Prescription.Base)], heavy.Blocks.Select(b => (Assert.Single(b.Movements), b.Prescription)));
        // A dumbbell heavy enough exists: DB Row, the first of the list, in strength.
        Assert.Equal([("DB Row", Prescription.Strength), ("Bicep curl", Prescription.Base)], light.Blocks.Select(b => (Assert.Single(b.Movements), b.Prescription)));
        // No variant can take strength: the first, in base, and base is the prescription of before.
        Assert.Equal([("DB Row+Bicep curl", Prescription.Base)], without.Blocks.Select(b => (string.Join('+', b.Movements), b.Prescription)));
        Assert.Equal([("DB Row+Bicep curl", Prescription.Base)], inBase.Blocks.Select(b => (string.Join('+', b.Movements), b.Prescription)));
        Assert.Equal(RenfoPlanner.For(chosen, Movements).Seconds, inBase.Seconds);
    }

    // #355: Wall walk and Kipping handstand push-up both list Strict press.
    [Fact]
    public void A_movement_that_supports_two_skills_of_different_types_is_proposed_once_with_strength()
    {
        Skill[] chosen = [Skills.Get("wall-walk"), Skills.Get("kipping-handstand-push-up")];
        var types = new Dictionary<string, RenfoType> { ["wall-walk"] = RenfoType.Base, ["kipping-handstand-push-up"] = RenfoType.Strength };

        var proposal = RenfoPlanner.For(chosen, Movements, types: types, maxes: Maxes);

        Assert.Single(proposal.Movements, "Strict press");
        Assert.Equal(Prescription.Strength, proposal.Blocks.Single(b => b.Movements.Contains("Strict press")).Prescription);
        Assert.Equal(RenfoType.Strength, RenfoPlanner.TypeOf("Strict press", chosen, types));
        // Overhead shrug is listed by the skill in base only; Push press by the skill in strength only.
        Assert.Equal(RenfoType.Base, RenfoPlanner.TypeOf("Overhead shrug", chosen, types));
        Assert.Equal(RenfoType.Strength, RenfoPlanner.TypeOf("Push press", chosen, types));
        // A movement no chosen skill lists works for the type of the movement it replaces.
        Assert.Equal(RenfoType.Base, RenfoPlanner.TypeOf("Back squat", chosen, types));
        Assert.Equal(RenfoType.Strength, RenfoPlanner.TypeOf("Back squat", chosen, types, replaced: "Push press"));
        Assert.Equal(RenfoType.Base, RenfoPlanner.TypeOf("Back squat", chosen, types, replaced: "Overhead shrug"));
    }

    // #355: Ring row, in base, would keep DB Row; Strict pull-up, in strength, keeps Pendlay row.
    [Fact]
    public void The_variant_of_a_skill_in_strength_wins_over_that_of_a_skill_in_base()
    {
        Skill[] chosen = [Skills.Get("ring-row"), Skills.Get("strict-pull-up")];
        var types = new Dictionary<string, RenfoType> { ["ring-row"] = RenfoType.Base, ["strict-pull-up"] = RenfoType.Strength };

        var proposal = RenfoPlanner.For(chosen, Movements, types: types, maxes: Maxes);

        Assert.Contains("Pendlay row", proposal.Movements);
        Assert.DoesNotContain("DB Row", proposal.Movements);
        Assert.Equal(Prescription.Strength, proposal.Blocks[0].Prescription);
        Assert.Contains("Pendlay row", proposal.Blocks[0].Movements);
    }

    // #355: a superset keeps its sets and rest, so the die offers it movements of its prescription only, in every tier.
    [Fact]
    public void In_a_superset_the_die_only_offers_movements_of_the_prescription_of_the_part()
    {
        Skill[] chosen = [Skills.Get("ring-row")];
        var types = new Dictionary<string, RenfoType> { ["ring-row"] = RenfoType.Strength };
        Prescription Of(string name, string replaced) =>
            RenfoPlanner.PrescriptionOf(Movements.Find(Movement.KeyOf(name))!, RenfoPlanner.TypeOf(name, chosen, types, replaced), Maxes);

        // Variants of a row in strength: Barbell row can take it, the two bells would be too light.
        var variants = RenfoPlanner.Alternatives("Pendlay row", chosen, Skills, Movements, ["Pendlay row"], [], superset: true, types, Maxes);
        Assert.Equal(["Barbell row"], variants.Names);
        // Alone in its part, every variant is offered: the part takes the sets and the rest of the one drawn.
        var alone = RenfoPlanner.Alternatives("Pendlay row", chosen, Skills, Movements, ["Pendlay row"], [], superset: false, types, Maxes);
        Assert.Equal(["Barbell row", "DB Row", "KB Row", "Plate row", "Snatch Grip Bent over Row"], alone.Names.Order(StringComparer.Ordinal));

        // The skill's own: for Bicep curl, in base, no row in strength.
        var own = RenfoPlanner.Alternatives("Bicep curl", chosen, Skills, Movements, ["Bicep curl"], [], superset: true, types, Maxes);
        Assert.Equal(["DB Row", "KB Row"], own.Names.Order(StringComparer.Ordinal));

        // Those of any skill: they work for the type of the movement replaced.
        var similar = RenfoPlanner.Alternatives("Barbell row", chosen, Skills, Movements, ["Barbell row"], ["Pendlay row"], superset: true, types, Maxes);
        Assert.NotEmpty(similar.Names);
        Assert.All(similar.Names, name => Assert.Equal(Prescription.Strength, Of(name, "Barbell row")));
    }

    // #355, ADR 0035: the type proposed from the progress on the skill.
    [Theory]
    [InlineData("ring-row", null, true, RenfoType.Strength)] // available
    [InlineData("ring-row", null, false, RenfoType.Base)] // available, no 1RM: it cannot take strength
    [InlineData("ring-row", 3, true, RenfoType.Transfer)] // in progress (#361)
    [InlineData("ring-row", 10, true, RenfoType.Base)] // achieved
    [InlineData("wall-walk", 1, true, RenfoType.Transfer)] // first rep
    [InlineData("wall-walk", 2, false, RenfoType.Transfer)] // transfer needs no 1RM: the skill is practised
    [InlineData("wall-walk", 3, true, RenfoType.Base)] // achieved
    [InlineData("bar-dip", 2, true, RenfoType.Transfer)]
    [InlineData("box-pull-up", 1, true, RenfoType.Transfer)]
    [InlineData("burpee", 2, true, RenfoType.Base)] // cardio has no transfer, and its goal is over 5
    [InlineData("single-under", null, true, RenfoType.Base)] // a rope skill, whatever the progress
    [InlineData("double-under", 1, true, RenfoType.Base)]
    [InlineData("triple-under", 1, true, RenfoType.Base)]
    [InlineData("crossover-single-under", null, true, RenfoType.Base)]
    [InlineData("double-under-crossover", null, true, RenfoType.Base)]
    public void The_proposed_type_follows_the_progress_on_the_skill(string key, int? level, bool withMaxes, RenfoType expected)
    {
        var progress = Skills.Progress(level is { } l ? new Dictionary<string, int> { [key] = l } : []);
        Dictionary<string, decimal> maxes = withMaxes ? Maxes : [];

        Assert.Equal(expected, RenfoPlanner.ProposedType(Skills.Get(key), progress, Movements, maxes));
        Assert.Equal(expected, RenfoPlanner.Types([Skills.Get(key)], progress, Movements, maxes)[key]);
    }

    // #355: the type asked when it can be chosen, else the proposed one.
    [Theory]
    [InlineData("ring-row", "base", true, RenfoType.Base)] // proposed in strength
    [InlineData("ring-row", "strength", true, RenfoType.Strength)]
    [InlineData("ring-row", "strength", false, RenfoType.Base)] // it cannot take strength
    [InlineData("ring-row", "transfer", true, RenfoType.Transfer)]
    [InlineData("ring-row", "transfer", false, RenfoType.Transfer)] // it needs no 1RM
    [InlineData("burpee", "transfer", false, RenfoType.Base)] // cardio has none: the proposed one
    [InlineData("ring-row", "Strength", true, RenfoType.Strength)] // not a type: the proposed one
    [InlineData("single-under", "strength", true, RenfoType.Strength)] // a rope skill is proposed in base, and can be changed
    [InlineData("single-under", "", true, RenfoType.Base)]
    public void A_type_asked_is_taken_when_it_can_be_chosen(string key, string asked, bool withMaxes, RenfoType expected)
    {
        var progress = Skills.Progress(new Dictionary<string, int>());
        Dictionary<string, decimal> maxes = withMaxes ? Maxes : [];

        var types = RenfoPlanner.Types([Skills.Get(key)], progress, Movements, maxes, new Dictionary<string, string> { [key] = asked, ["unknown"] = "strength" });

        Assert.Equal(expected, Assert.Single(types).Value);
        Assert.Equal(withMaxes, RenfoPlanner.CanTakeStrength(Skills.Get(key), Movements, maxes));
    }

    // #361: a skill in transfer opens with the skill itself once a rep is done, else its first regression.
    [Theory]
    [InlineData("strict-pull-up", 2, "Strict pull-up", PracticeKind.Skill, 5, 120)] // half of 2 reps, at least 1
    [InlineData("kipping-pull-up", 5, "Kipping pull-up", PracticeKind.Skill, 5, 120)]
    [InlineData("wall-handstand-hold", 40, "Wall handstand hold", PracticeKind.Hold, 5, 120)] // half of the best, in seconds
    [InlineData("double-under", 20, "Double under", PracticeKind.Rope, 5, 60)]
    public void A_skill_in_transfer_practises_the_skill_itself_once_a_rep_is_done(string key, int level, string movement, PracticeKind kind, int sets, int rest)
    {
        var skill = Skills.Get(key);
        var progress = Skills.Progress(new Dictionary<string, int> { [key] = Math.Min(level, skill.Full) });

        var (name, practice, prescription) = RenfoPlanner.PracticeOf(skill, progress, Movements)!.Value;

        Assert.Equal((movement, kind), (name, practice.Kind));
        Assert.Equal((sets, Math.Max(1, Math.Min(level, skill.Full) / 2), rest), (prescription.Sets, prescription.Reps, prescription.RestSeconds));
    }

    [Theory]
    [InlineData("pistol-squat", "Box pistol squat", PracticeKind.Easier, 4, 3, 6, 120)]
    [InlineData("strict-pull-up", "Negative pull-up", PracticeKind.Negative, 5, 1, 3, 120)]
    [InlineData("kipping-pull-up", "Kip swing", PracticeKind.Drill, 5, 5, 10, 60)]
    [InlineData("box-knee-raise", "Hollow hold", PracticeKind.ShortHold, 5, 5, 20, 90)]
    public void Before_a_first_rep_a_skill_in_transfer_practises_its_first_regression(string key, string movement, PracticeKind kind, int sets, int min, int max, int rest)
    {
        var progress = Skills.Progress(new Dictionary<string, int>());

        var (name, practice, prescription) = RenfoPlanner.PracticeOf(Skills.Get(key), progress, Movements)!.Value;

        Assert.Equal(Skills.Get(key).Regressions[0].Movement, name);
        Assert.Equal((movement, kind), (name, practice.Kind));
        Assert.Equal((sets, min, max, rest, 0m), (prescription.Sets, prescription.MinReps, prescription.MaxReps, prescription.RestSeconds, prescription.LoadShare));
    }

    [Fact]
    public void A_proposal_for_a_skill_in_transfer_starts_with_its_practice_then_up_to_two_loaded_movements()
    {
        var skill = Skills.Get("strict-pull-up");
        var progress = Skills.Progress(new Dictionary<string, int> { ["strict-pull-up"] = 2 });
        var types = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Transfer };

        var proposal = RenfoPlanner.For([skill], Movements, types: types, maxes: Maxes, progress: progress);

        var first = proposal.Blocks[0];
        Assert.Equal(["Strict pull-up"], first.Movements);
        Assert.Equal(PracticeKind.Skill, first.Practice!.Kind);
        Assert.All(proposal.Blocks.Skip(1), b => Assert.Null(b.Practice));
        Assert.InRange(proposal.Blocks.Skip(1).Sum(b => b.Movements.Count), 1, RenfoPlanner.MaxLoadedInTransfer);
        Assert.InRange(proposal.Movements.Count(), 2, RenfoPlanner.MaxMovements);
        Assert.InRange(proposal.Blocks.Count, 2, RenfoPlanner.MaxBlocks);
        Assert.True(proposal.Seconds + RenfoPlanner.WarmupSeconds <= RenfoPlanner.MaxSeconds);
    }

    // #314: with no 1RM nothing can be loaded, and the practice is still proposed.
    [Fact]
    public void A_skill_in_transfer_is_proposed_without_any_1RM()
    {
        var skill = Skills.Get("wall-walk");
        var progress = Skills.Progress(new Dictionary<string, int>());
        var types = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Transfer };

        var proposal = RenfoPlanner.For([skill], Movements, types: types, maxes: new Dictionary<string, decimal>(), progress: progress);

        Assert.Equal(skill.Regressions[0].Movement, proposal.Blocks[0].Movements.Single());
        Assert.NotNull(proposal.Blocks[0].Practice);
    }

    // #361: the die offers the other regressions of the skill in place of the practice.
    [Fact]
    public void The_die_replaces_a_practice_by_another_regression_of_its_skill()
    {
        var skill = Skills.Get("strict-pull-up");
        var progress = Skills.Progress(new Dictionary<string, int>());
        var types = new Dictionary<string, RenfoType> { [skill.Key] = RenfoType.Transfer };
        var first = skill.Regressions[0].Movement;

        var (names, _) = RenfoPlanner.Alternatives(first, [skill], Skills, Movements, [first], [], types: types, maxes: Maxes, progress: progress);

        Assert.Equal(skill.Regressions.Skip(1).Select(r => r.Movement), names);
        Assert.DoesNotContain(first, names);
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
        var skillsets = RenfoPlanner.Skillsets(["push-up", "ring-row"], Skills, Movements);

        // DB Row builds towards pulling first, whatever the order of the choice.
        Assert.Equal("pulling", skillsets["db row"]);
        Assert.Contains("pushing", skillsets.Values);
        Assert.Empty(RenfoPlanner.Skillsets([], Skills, Movements));
    }

    // #1251
    [Fact]
    public void Every_practice_of_a_skill_in_transfer_has_its_skillset()
    {
        foreach (var skill in Skills.All.Where(RenfoPlanner.CanTransfer))
        {
            var skillsets = RenfoPlanner.Skillsets([skill.Key], Skills, Movements);
            string[] practices = [Movements.OfSkill(skill)!.Name, .. skill.Regressions.Select(r => r.Movement)];
            Assert.All(practices, name => Assert.Equal(skill.Skillset, skillsets.GetValueOrDefault(Movement.KeyOf(name))));
        }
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
    public void Every_bell_movement_a_skill_or_a_lift_depends_on_has_a_reference_lift_or_none_on_purpose()
    {
        var proposable = Skills.All.SelectMany(s => s.SupportedBy).Concat(Movements.All.SelectMany(l => l.SupportedBy))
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
    public void Every_barbell_movement_a_skill_or_a_lift_depends_on_has_a_reference_lift_or_none_on_purpose()
    {
        var proposable = Skills.All.SelectMany(s => s.SupportedBy).Concat(Movements.All.SelectMany(l => l.SupportedBy))
            .Select(s => Movements.Find(Movement.KeyOf(s.Movement))!)
            .Where(m => !m.IsLift && m.Implements is { } i && i.Contains("barbell"))
            .Select(m => m.Name)
            .Distinct()
            .Order(StringComparer.Ordinal);
        // #529: the research of #525 gives no load for it.
        string[] withoutLoad = ["Overhead lunge"];

        Assert.Equal(proposable, RenfoPlanner.BarbellReferences.Keys.Concat(withoutLoad).Order(StringComparer.Ordinal));
        Assert.All(RenfoPlanner.BarbellReferences.Values, r => Assert.True(Movements.Find(Movement.KeyOf(r.Lift))!.IsLift));
    }

    // #358: the loads a hold starts with, 65 % of its share of the 1RM, to the nearest 5 kg and never under the bar.
    [Theory]
    [InlineData("Overhead hold", 50, 35)]
    [InlineData("Front rack hold", 80, 50)]
    [InlineData("Overhead hold", 20, 20)]
    public void A_loaded_hold_starts_from_the_1RM_of_its_lift(string name, int max, int load) =>
        Assert.Equal(load, RenfoPlanner.BarbellLoad(max, RenfoPlanner.BarbellReferences[name].Share, Prescription.Base));

    // #714: for the holds alone, from a lift to one of the catalogue.
    [Fact]
    public void Only_a_loaded_hold_is_loaded_from_an_estimated_lift()
    {
        Assert.Equal(("Back squat", 0.82m), RenfoPlanner.HoldEstimates["Front rack hold"]);
        Assert.All(RenfoPlanner.HoldEstimates, e => Assert.True(RenfoPlanner.IsLoadedHold(e.Key) && RenfoPlanner.BarbellReferences.ContainsKey(e.Key) && Movements.Find(Movement.KeyOf(e.Value.From))!.IsLift));
    }

    [Fact]
    public void A_plan_is_dated_today_or_later_and_has_no_score()
    {
        var today = new DateTime(2026, 12, 13);
        var renfo = new PartFields(PartType.Accessory, "Renfo");
        var amrap = new PartFields(PartType.Amrap, "Cindy", DurationMinutes: "20", Rounds: "3");

        Assert.True(SessionInput.Validate(today.AddDays(3), null, [renfo], today, planned: true).Value!.Planned);
        Assert.False(SessionInput.Validate(today, null, [renfo], today).Value!.Planned);
        Assert.Equal([SessionError.DateInPast], SessionInput.Validate(today.AddDays(-1), null, [renfo], today, planned: true).Errors.Select(e => e.Code));
        // ADR 0049: a plan may hold a WOD, but not its score.
        Assert.Equal([SessionError.ScoreTooEarly], SessionInput.Validate(today, null, [amrap], today, planned: true).Errors.Select(e => e.Code));
    }

    private static bool Power(string name) => Movements.Find(Movement.KeyOf(name))!.Power;

    private static string Gesture(string name) => Movements.Find(Movement.KeyOf(name))!.Gesture;

    private static IReadOnlyList<string> Principal(string name) => Movements.Find(Movement.KeyOf(name))!.Muscles.Principal;
}
