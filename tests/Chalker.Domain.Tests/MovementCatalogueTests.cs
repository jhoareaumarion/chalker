namespace Chalker.Domain.Tests;

// #25, ADR 0007, ADR 0013: the committed seed file holds the signed-off lifts and follows the data model.
public class MovementCatalogueTests
{
    private static readonly string[] SignedOffLifts =
    [
        "Back squat", "Front squat", "Overhead squat", "Deadlift", "Sumo deadlift", "Romanian deadlift", "Hip thrust",
        "Strict press", "Push press", "Push jerk", "Split jerk", "Bench press", "Clean", "Power clean", "Squat clean",
        "Hang power clean", "Hang clean", "Muscle clean", "Clean and jerk", "Snatch", "Power snatch", "Hang power snatch", "Sots press", "Thruster",
    ];

    [Fact]
    public void The_committed_seed_file_holds_exactly_the_24_signed_off_lifts_written_as_listed()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        var lifts = catalogue.All.Where(m => m.IsLift).Select(m => m.Name).ToList();

        Assert.Equal(SignedOffLifts.Order(StringComparer.Ordinal), lifts.Order(StringComparer.Ordinal));
    }

    // #60: the owner's list of movements, none of them a lift.
    private static readonly string[] SignedOffMovements =
    [
        "Run", "Ski erg", "Bike erg", "Row erg", "Echo bike", "Pull-up", "Chest-to-bar pull-up", "Muscle-up", "Box muscle-up",
        "Kipping muscle-up", "Ring muscle-up", "Ring row", "Burpee", "Burpee broad jump", "Burpee over the bar", "Handstand push-up",
        "Wall walk", "Air squat", "Push-up", "Knee push-up", "Wall ball", "Single under", "Double under", "Bicep curl",
        "Russian twist", "American kettlebell swing", "Russian kettlebell swing", "Farmer carry", "Handstand walk", "Walking lunge",
        "Front lunge", "Back lunge", "Front rack lunge", "Overhead lunge", "Devil press", "Box step-up", "Box jump over",

        // #99: dumbbell, kettlebell and box versions.
        "DB Farmer carry", "KB Farmer carry", "DB Walking lunge", "KB Walking lunge", "DB Front lunge", "KB Front lunge", "DB Back lunge",
        "KB Back lunge", "DB Front rack lunge", "KB Front rack lunge", "DB Overhead lunge", "KB Overhead lunge", "DB Box step-up",
        "KB Box step-up", "Box pull-up", "Box pike push-up", "Box pistol squat", "Box dip",

        // #314: pressing without equipment.
        "Pike push-up",

        // Box progressions of the hanging movements, toes-to-bar and box jump.
        "Toes-to-bar", "Box jump", "Box chest-to-bar pull-up", "Single-leg box pull-up",
        "Single-leg box chest-to-bar pull-up", "Single-leg box muscle-up", "Box knee raise",

        // Static holds, timed in seconds.
        "Plank", "Side plank", "Hollow hold", "Arch hold", "L-sit", "Handstand hold", "Wall sit", "Dead hang",
        "Chin-over-bar hold", "Ring support hold", "Front rack hold", "Overhead hold",

        // #202: barbell and dumbbell strength work that builds towards the skills.
        "Barbell row", "DB Row", "DB Pullover", "DB Strict press", "DB Bench press", "Incline bench press", "Wrist curl", "Reverse wrist curl",
        "Overhead shrug", "DB Prone overhead raise", "DB Bulgarian split squat", "DB Single-leg Romanian deadlift", "DB Step-down", "Standing calf raise", "DB Goblet squat",

        // Kettlebell work that builds towards the skills.
        "KB Goblet squat", "KB Strict press", "KB Row", "KB Bottom-up press",

        // #352: two more variants, of the row and of the squat.
        "Pendlay row", "DB Cyclist goblet squat",

        // #220: warm-up movements.
        "Inchworm", "Scap pull-up", "Band pull-apart", "Scap push-up", "PVC pass-through", "Dead bug", "Glute bridge", "Cossack squat",
        "Wrist circles",

        // #360: a movement for every skill that can have a Renfo, and the regressions that were missing.
        "Kipping pull-up", "Strict pull-up", "Butterfly pull-up", "Strict chest-to-bar pull-up", "Negative pull-up",
        "False-grip ring pull-up", "Bar muscle-up", "Strict ring muscle-up", "Toe-assisted ring muscle-up", "Bar dip", "Negative bar dip",
        "Ring dip", "Negative ring dip", "Wall handstand hold", "Freestanding handstand", "Handstand scissor balance",
        "Kipping handstand push-up", "Strict handstand push-up", "Deficit handstand push-up", "Chest-to-wall handstand push-up",
        "Freestanding handstand push-up", "Ring handstand push-up", "Negative handstand push-up", "Handstand walk pirouette",
        "Handstand shoulder tap", "Box pike walk", "Hanging knee raise", "Kip swing", "Knees-to-elbows", "V-up", "Hip extension",
        "GHD sit-up", "Pistol squat", "Assisted pistol squat", "Triple-under", "Crossover single-under", "Double-under crossover",
        "Jump without rope", "Rope climb", "Legless rope climb", "Lying-to-standing rope climb", "Lay-to-stand rope pull",
        "Rope foot lock", "Pegboard", "Burpee box jump-over",

        // #95: a rest between movements.
        "Rest",

        // Data requests from athletes (chalker-feedbacks#8, #9).
        "Plate row", "Offset push-up",

        // #527: the movements that support a lift.
        "Nordic hamstring curl", "Close-grip bench press", "Pin press", "DB Overhead triceps extension", "Jerk dip squat", "Clean pull",
        "Snatch pull", "Snatch balance",

        // #615: the benchmarks' movements that were missing (ADR 0047).
        "Sit-up", "Jumping pull-up",

        // Data request from an athlete (chalker-feedbacks#16).
        "Snatch Grip Bent over Row",
        // Data request chalker-feedbacks#20 (#793).
        "Half wall walk",

        // Data request from an athlete (chalker-feedbacks#25).
        "DB Snatch",

        // Added in the app by the owner (2027-01-01).
        "DB Front squat",

        // Added in the app by the owner, without a load (#1413).
        "DB Power clean",

        // Asked by the owner (#1417).
        "DB Hang power clean",
    ];

    [Fact]
    public void The_committed_seed_file_holds_exactly_the_169_signed_off_movements_in_their_groups()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        var movements = catalogue.All.Where(m => !m.IsLift).ToList();

        Assert.Equal(SignedOffMovements.Order(StringComparer.Ordinal), movements.Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.Equal([("cardio", 11), ("gymnastics", 106), ("rest", 1), ("weights", 51)], movements.GroupBy(m => m.Group!).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, g.Count())));
        Assert.All(movements.Where(m => !m.IsRest), m => Assert.NotEmpty(m.Muscles.Principal));
        Assert.True(Assert.Single(movements, m => m.IsRest).Name == "Rest");
    }

    [Fact]
    public void The_implement_versions_have_the_muscles_and_group_of_the_movement_they_come_from()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));
        SeedMovement Of(string name) => catalogue.Find(name.ToLowerInvariant())!;

        foreach (var generic in new[] { "Farmer carry", "Walking lunge", "Front lunge", "Back lunge", "Front rack lunge", "Overhead lunge", "Box step-up" })
        {
            foreach (var (prefix, implement) in new[] { ("DB", "dumbbell"), ("KB", "kettlebell") })
            {
                var version = Of($"{prefix} {generic}");
                Assert.Equal(Of(generic).Muscles, version.Muscles, new MusclesComparer());
                Assert.Equal(Of(generic).Group, version.Group);
                Assert.Contains(implement, version.Implements!);
            }
        }

        foreach (var (box, source) in new[] { ("Box pull-up", "Pull-up"), ("Box pike push-up", "Handstand push-up"), ("Box pistol squat", "Air squat"), ("Box dip", "Push-up"), ("Box chest-to-bar pull-up", "Chest-to-bar pull-up"), ("Single-leg box pull-up", "Pull-up"), ("Single-leg box chest-to-bar pull-up", "Chest-to-bar pull-up"), ("Single-leg box muscle-up", "Box muscle-up") })
        {
            Assert.Equal(Of(source).Muscles, Of(box).Muscles, new MusclesComparer());
            Assert.Contains("box", Of(box).Implements!);
        }

        Assert.Equal(["dumbbell"], Of("Devil press").Implements!);
        Assert.Equal(["kettlebell"], Of("Russian kettlebell swing").Implements!);
        Assert.Equal(["box", "pull-up-bar"], Of("Box muscle-up").Implements!);
        Assert.Equal(["dumbbell", "box"], Of("DB Box step-up").Implements!);
    }

    private sealed class MusclesComparer : IEqualityComparer<MuscleLevels>
    {
        public bool Equals(MuscleLevels? x, MuscleLevels? y) =>
            x!.Principal.SequenceEqual(y!.Principal) && x.Secondary.SequenceEqual(y.Secondary) && x.Support.SequenceEqual(y.Support);

        public int GetHashCode(MuscleLevels obj) => 0;
    }

    [Fact]
    public void Every_seeded_lift_has_a_family_and_works_at_least_one_principal_muscle()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        Assert.All(catalogue.All.Where(m => m.IsLift), lift =>
        {
            Assert.Contains(lift.Family, MovementCatalogue.Families);
            Assert.NotEmpty(lift.Muscles.Principal);
        });
    }

    [Fact]
    public void A_seeded_movement_is_found_by_its_name_key()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        var squat = catalogue.Find(Movement.KeyOf("  BACK Squat "));

        Assert.Equal("squat", squat?.Family);
        Assert.Equal(["quads", "glutes"], squat?.Muscles.Principal);
    }

    [Theory]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "legs", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "needs a family")]
    [InlineData("""{ "name": "Back squat", "lift": true, "muscles": { "principal": [], "secondary": [], "support": [] } }""", "needs a family")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "group": "weights", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "not a group")]
    [InlineData("""{ "name": "Pull-up", "lift": false, "muscles": { "principal": [], "secondary": [], "support": [] } }""", "needs a group")]
    [InlineData("""{ "name": "Pull-up", "lift": false, "group": "gymnastics", "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "only a lift has a family")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "muscles": { "principal": ["quadz"], "secondary": [], "support": [] } }""", "unknown muscle 'quadz'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "muscles": { "principal": ["quads"], "secondary": [], "support": ["quads"] } }""", "'quads' is listed more than once")]
    [InlineData("""{ "name": "X", "lift": true, "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "2 to 60 characters")]
    [InlineData("""{ "name": " Back squat", "lift": true, "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "leading or trailing spaces")]
    [InlineData("""{ "name": "Back squat", "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "'lift' is required")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat" }""", "'muscles' is required")]
    [InlineData("""{ "name": "Clean", "lift": true, "family": "clean", "maxRatio": 1.2, "muscles": { "principal": [], "secondary": [], "support": [] } }""", "only a lift has a 'maxRatio'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "variantOf": "Squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "'variantOf' is a key in kebab case")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "variantOf": "single_leg", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "'variantOf' is a key in kebab case")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "variantOf": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "the only movement of the family of variants 'squat'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "isolation": true, "power": true, "muscles": { "principal": [], "secondary": [], "support": [] } }""", "an isolation or a power one, not both")]
    [InlineData("""{ "name": "Rest", "lift": false, "group": "rest", "rest": true, "power": true }""", "a rest is in the 'rest' group")]
    [InlineData("""{ "name": "DB Row", "lift": false, "group": "weights", "perSide": "hand", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "'perSide' is 'arm' or 'leg'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "perSide": "leg", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "has 'perSide'")]
    [InlineData("""{ "name": "Side plank", "lift": false, "group": "weights", "unit": "s", "perSide": "arm", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "has 'perSide'")]
    [InlineData("""{ "name": "Rest", "lift": false, "group": "rest", "rest": true, "perSide": "arm" }""", "has 'perSide'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "colour": "red", "muscles": { "principal": [], "secondary": [], "support": [] } }""", "not valid")]
    public void A_movement_that_breaks_a_rule_is_refused(string movement, string expected)
    {
        var error = Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse($$"""{ "movements": [{{movement}}] }"""));

        Assert.Contains(error.Errors, e => e.Contains(expected, StringComparison.Ordinal));
    }

    // #995: the movements whose reps are those of each side.
    [Fact]
    public void The_seeded_movements_done_one_side_after_the_other_say_which_side()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        string[] Of(string side) => [.. catalogue.All.Where(m => m.PerSide == side).Select(m => m.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(["Bicep curl", "DB Row", "KB Bottom-up press", "KB Row", "Reverse wrist curl", "Wrist curl"], Of("arm"));
        Assert.Equal(["DB Bulgarian split squat", "DB Single-leg Romanian deadlift", "DB Step-down", "Front rack lunge"], Of("leg"));
        Assert.Null(catalogue.Find("db goblet squat")!.PerSide);
    }

    // #527, ADR 0046: the supports of each lift.
    private const string Muscles = """ "muscles": { "principal": [], "secondary": [], "support": [] } """;

    [Theory]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Back squat", "level": "principal", "evidence": "emg" } ], MUSCLES }, { "name": "Plank", "lift": false, "group": "weights", MUSCLES }""", "its own support")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Plank", "level": "principal", "evidence": "emg" }, { "movement": "PLANK", "level": "support", "evidence": "emg" } ], MUSCLES }, { "name": "Plank", "lift": false, "group": "weights", MUSCLES }""", "'PLANK' is listed twice")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Plonk", "level": "principal", "evidence": "emg" } ], MUSCLES }""", "unknown movement 'Plonk'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Rest", "level": "principal", "evidence": "emg" } ], MUSCLES }, { "name": "Rest", "lift": false, "group": "rest", "rest": true }""", "unknown movement 'Rest'")]
    [InlineData("""{ "name": "Plank", "lift": false, "group": "weights", "supportedBy": [ { "movement": "Plank", "level": "principal", "evidence": "emg" } ], MUSCLES }""", "only a lift has 'supportedBy'")]
    [InlineData("""{ "name": "Plank", "lift": false, "group": "weights", "techniqueLimited": true, MUSCLES }""", "only a lift has 'supportedBy'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "techniqueLimited": true, MUSCLES }""", "'techniqueLimited' needs a 'supportedBy'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Plank", "level": "huge", "evidence": "emg" } ], MUSCLES }, { "name": "Plank", "lift": false, "group": "weights", MUSCLES }""", "not valid")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "supportedBy": [ { "movement": "Plank", "level": "principal", "evidence": "emg", "fallback": true } ], MUSCLES }, { "name": "Plank", "lift": false, "group": "weights", MUSCLES }""", "fallback mark")]
    public void A_support_of_a_lift_that_breaks_a_rule_is_refused(string movements, string expected)
    {
        var error = Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse($$"""{ "movements": [{{movements.Replace("MUSCLES", Muscles.Trim())}}] }"""));

        Assert.Contains(error.Errors, e => e.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_lift_reads_its_supports_in_order_and_may_be_limited_by_technique()
    {
        var catalogue = MovementCatalogue.Parse($$"""
            { "movements": [
              { "name": "Clean", "lift": true, "family": "clean", "techniqueLimited": true, "supportedBy": [
                { "movement": "Plank", "level": "secondary", "evidence": "coaching" }, { "movement": "Back squat", "level": "support", "evidence": "weakTraining" } ], {{Muscles}} },
              { "name": "Back squat", "lift": true, "family": "squat", {{Muscles}} },
              { "name": "Plank", "lift": false, "group": "weights", {{Muscles}} } ] }
            """);

        var clean = catalogue.Find("clean")!;
        Assert.True(clean.TechniqueLimited);
        Assert.Equal([new SkillSupport("Plank", SupportLevel.Secondary, SupportEvidence.Coaching), new SkillSupport("Back squat", SupportLevel.Support, SupportEvidence.WeakTraining)], clean.SupportedBy);
        Assert.Empty(catalogue.Find("back squat")!.SupportedBy);
    }

    [Fact]
    public void The_committed_seed_file_holds_the_signed_off_supports_of_the_lifts()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        // The pause variants are left out (owner, 2026-12-16): the next support moves up.
        Assert.Equal(
            ["Front squat", "DB Bulgarian split squat", "Romanian deadlift", "Hip extension", "Plank"],
            catalogue.Find("back squat")!.SupportedBy.Select(s => s.Movement));
        Assert.Equal(new SkillSupport("Front squat", SupportLevel.Principal, SupportEvidence.Emg), catalogue.Find("back squat")!.SupportedBy[0]);
        Assert.Equal(["Clean pull", "Front squat", "Back squat", "Deadlift", "Front rack hold"], catalogue.Find("squat clean")!.SupportedBy.Select(s => s.Movement));
        Assert.DoesNotContain(catalogue.All.SelectMany(m => m.SupportedBy), s => s.Movement.Contains("ause", StringComparison.Ordinal));

        // A lift is offered for a Renfo when it has supports; the research leaves these out.
        Assert.Equal(
            ["Back squat", "Bench press", "Clean", "Clean and jerk", "Deadlift", "Front squat", "Power clean", "Power snatch", "Push jerk", "Push press", "Snatch", "Split jerk", "Squat clean", "Strict press", "Sumo deadlift"],
            catalogue.All.Where(m => m.SupportedBy.Count > 0).Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.All(catalogue.All.Where(m => m.SupportedBy.Count > 0), m => Assert.True(m.IsLift, m.Name));
        Assert.Equal(
            ["Clean", "Clean and jerk", "Push jerk", "Snatch", "Split jerk", "Squat clean"],
            catalogue.All.Where(m => m.TechniqueLimited).Select(m => m.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Nordic hamstring curl", null, null, "hamstrings")]
    [InlineData("Close-grip bench press", "kg", "barbell", "triceps")]
    [InlineData("Pin press", "kg", "barbell", "pecs")]
    [InlineData("DB Overhead triceps extension", "kg", "dumbbell", "triceps")]
    [InlineData("Jerk dip squat", "kg", "barbell", "quads")]
    [InlineData("Clean pull", "kg", "barbell", "glutes")]
    [InlineData("Snatch pull", "kg", "barbell", "glutes")]
    [InlineData("Snatch balance", "kg", "barbell", "quads")]
    public void The_movements_added_for_the_lifts_have_their_unit_implement_and_muscles(string name, string? unit, string? implement, string principal)
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));
        var movement = catalogue.Find(name.ToLowerInvariant())!;

        Assert.False(movement.IsLift);
        Assert.Equal("weights", movement.Group);
        Assert.Equal(unit, movement.Unit is { } u ? Quantity.Code(u) : null);
        Assert.Equal(implement is null ? [] : [implement], movement.Implements ?? []);
        Assert.Contains(principal, movement.Muscles.Principal);
    }

    // #351, ADR 0035: the families of variants the owner signed off.
    [Fact]
    public void The_committed_seed_file_holds_the_signed_off_families_of_variants()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        var families = catalogue.All.Where(m => m.VariantOf is not null)
            .GroupBy(m => m.VariantOf!)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Name).Order(StringComparer.Ordinal).ToArray());

        Assert.Equal(["clean", "hinge", "hip-thrust", "horizontal-press", "overhead-press", "overhead-squat", "row", "single-leg-squat", "snatch", "squat"], families.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["Barbell row", "DB Row", "KB Row", "Pendlay row", "Plate row", "Snatch Grip Bent over Row"], families["row"]);
        Assert.Equal(["Bench press", "Close-grip bench press", "DB Bench press", "Incline bench press", "Pin press"], families["horizontal-press"]);
        // #527, ADR 0046: a Renfo of a lift never holds two cleans, two snatches, or an overhead squat and a snatch balance.
        Assert.Equal(["Clean", "Clean and jerk", "DB Hang power clean", "DB Power clean", "Hang clean", "Hang power clean", "Muscle clean", "Power clean", "Squat clean"], families["clean"]);
        Assert.Equal(["DB Snatch", "Hang power snatch", "Power snatch", "Snatch"], families["snatch"]);
        Assert.Equal(["Overhead squat", "Snatch balance"], families["overhead-squat"]);
        Assert.Equal(["DB Single-leg Romanian deadlift", "Romanian deadlift"], families["hinge"]);
        Assert.Equal(["Glute bridge", "Hip thrust"], families["hip-thrust"]);
        Assert.Equal(["DB Strict press", "KB Strict press", "Strict press"], families["overhead-press"]);
        Assert.Equal(["Back squat", "DB Cyclist goblet squat", "DB Front squat", "DB Goblet squat", "Front squat", "KB Goblet squat"], families["squat"]);
        Assert.Equal(["DB Bulgarian split squat", "DB Step-down", "Front rack lunge"], families["single-leg-squat"]);
    }

    private static readonly QuantityUnit?[] NotReps = [QuantityUnit.Second, QuantityUnit.Minute, QuantityUnit.Cal, QuantityUnit.CalPerHour];

    // #305: the ladders of scaling the owner signed off, easiest first, are an ordered field of their own.
    [Fact]
    public void The_committed_seed_file_holds_the_signed_off_ladders_in_order()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));
        string[] Ladder(string name) => [.. catalogue.LadderOf(name)!.Select(m => m.Name)];

        Assert.Equal(["Knee push-up", "Push-up", "Pike push-up", "Box pike push-up", "Kipping handstand push-up", "Strict handstand push-up", "Deficit handstand push-up"], Ladder("push-up"));
        Assert.Equal(["Ring row", "Box pull-up", "Single-leg box pull-up", "Pull-up", "Strict pull-up"], Ladder("strict pull-up"));
        Assert.Equal(["Box chest-to-bar pull-up", "Single-leg box chest-to-bar pull-up", "Chest-to-bar pull-up", "Strict chest-to-bar pull-up"], Ladder("chest-to-bar pull-up"));
        Assert.Equal(["Box knee raise", "Hanging knee raise", "Knees-to-elbows", "Toes-to-bar"], Ladder("toes-to-bar"));
        Assert.Equal(["Box muscle-up", "Single-leg box muscle-up", "Bar muscle-up"], Ladder("box muscle-up"));
        Assert.Equal(["Toe-assisted ring muscle-up", "Ring muscle-up", "Strict ring muscle-up"], Ladder("ring muscle-up"));
        Assert.Equal(["Box dip", "Negative bar dip", "Bar dip", "Negative ring dip", "Ring dip"], Ladder("bar dip"));
        Assert.Equal(["Air squat", "Box pistol squat", "Assisted pistol squat", "Pistol squat"], Ladder("air squat"));
        Assert.Equal(["Box step-up", "Box jump", "Box jump over"], Ladder("box jump"));
        Assert.Equal(["Single under", "Double under", "Triple-under"], Ladder("double under"));
        Assert.Equal(["Lying-to-standing rope climb", "Rope climb", "Legless rope climb"], Ladder("rope climb"));
        Assert.Equal(11, catalogue.All.Where(m => m.Ladder is not null).Select(m => m.Ladder).Distinct().Count());
        // The generic movements of a skill, and Kipping pull-up, are in none.
        Assert.Null(catalogue.LadderOf("handstand push-up"));
        Assert.Null(catalogue.LadderOf("muscle-up"));
        Assert.Null(catalogue.LadderOf("kipping pull-up"));
        // Every rung counts reps, so that a variant keeps the reps of the set.
        Assert.All(catalogue.All.Where(m => m.Ladder is not null), m => Assert.DoesNotContain(m.Unit, NotReps));
    }

    [Theory]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "Push up", "rung": 1, MUSCLES }""", "'ladder' is a key in kebab case")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 0, MUSCLES }""", "'rung' counts from 1")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "up", MUSCLES }""", "'ladder' and 'rung' go together")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "rung": 1, MUSCLES }""", "'ladder' and 'rung' go together")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 1, MUSCLES }""", "the only rung of the ladder 'up'")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 1, MUSCLES }, { "name": "B move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 3, MUSCLES }""", "numbers its rungs 1, 3")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 1, MUSCLES }, { "name": "B move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 1, MUSCLES }""", "numbers its rungs 1, 1")]
    [InlineData("""{ "name": "A move", "lift": false, "group": "gymnastics", "unit": "s", "ladder": "up", "rung": 1, MUSCLES }, { "name": "B move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 2, MUSCLES }""", "neither a lift, a rest nor a movement timed")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "ladder": "up", "rung": 1, MUSCLES }, { "name": "B move", "lift": false, "group": "gymnastics", "ladder": "up", "rung": 2, MUSCLES }""", "neither a lift, a rest nor a movement timed")]
    public void A_ladder_that_breaks_a_rule_is_refused(string movements, string expected)
    {
        var error = Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse($$"""{ "movements": [{{movements.Replace("MUSCLES", Muscles.Trim())}}] }"""));

        Assert.Contains(error.Errors, e => e.Contains(expected, StringComparison.Ordinal));
    }

    // #354, ADR 0035: the two marks the owner signed off. Overhead squat has none.
    [Fact]
    public void The_committed_seed_file_holds_the_signed_off_power_and_isolation_marks()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        Assert.Equal(["Hang power clean", "Hang power snatch", "Push jerk"], catalogue.All.Where(m => m.Power).Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["Bicep curl", "DB Overhead triceps extension", "DB Prone overhead raise", "DB Pullover", "KB Bottom-up press", "Nordic hamstring curl", "Overhead shrug", "Standing calf raise", "Wrist curl"],
            catalogue.All.Where(m => m.Isolation).Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(catalogue.All, m => m.Power && m.Isolation);
        Assert.False(catalogue.Find("overhead squat")!.Power);
    }

    // #352: each takes the implement of its name and the muscles of the movement it is a variant of.
    [Theory]
    [InlineData("Pendlay row", "barbell", "row", "Barbell row")]
    [InlineData("DB Cyclist goblet squat", "dumbbell", "squat", "DB Goblet squat")]
    public void The_two_added_variants_have_the_implement_family_and_muscles_signed_off(string name, string implement, string family, string source)
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));
        var movement = catalogue.Find(name.ToLowerInvariant())!;

        Assert.Equal([implement], movement.Implements!);
        Assert.Equal(family, movement.VariantOf);
        Assert.Equal(QuantityUnit.Kg, movement.Unit);
        Assert.False(movement.Drop);
        Assert.Equal(catalogue.Find(source.ToLowerInvariant())!.Muscles, movement.Muscles, new MusclesComparer());
    }

    [Fact]
    public void A_movement_without_a_family_of_variants_is_alone_in_its_gesture()
    {
        var catalogue = MovementCatalogue.Parse(File.ReadAllText(SeedFile()));

        // Thruster is of the lift family squat, and not a variant of the squat (ADR 0035).
        Assert.Null(catalogue.Find("thruster")!.VariantOf);
        Assert.Equal(catalogue.Find("back squat")!.Gesture, catalogue.Find("kb goblet squat")!.Gesture);
        Assert.Equal(catalogue.All.Count(m => m.VariantOf is null) + 10, catalogue.All.Select(m => m.Gesture).Distinct().Count());
    }

    [Fact]
    public void Two_names_that_differ_only_by_case_are_refused()
    {
        const string json = """
            { "movements": [
              { "name": "Back squat", "lift": true, "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } },
              { "name": "back SQUAT", "lift": true, "family": "squat", "muscles": { "principal": [], "secondary": [], "support": [] } }
            ] }
            """;

        var error = Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse(json));

        Assert.Contains(error.Errors, e => e.Contains("listed twice", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "movements": [] }""")]
    [InlineData("""not json""")]
    public void An_empty_or_unreadable_file_is_refused(string json) =>
        Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse(json));

    internal static string SeedFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory.FullName, "seed", "movements.json");
    }
}
