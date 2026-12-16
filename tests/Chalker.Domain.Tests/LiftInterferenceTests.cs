namespace Chalker.Domain.Tests;

// #546, ADR 0045, lift-interference.md: which lifts interfere, how much and why, from the seed's patterns.
public class LiftInterferenceTests
{
    private const string Muscles = """ "muscles": { "principal": [], "secondary": [], "support": [] } """;

    private static readonly MovementCatalogue Seed = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static Interference? Between(string a, string b)
    {
        var forward = LiftInterference.Between(Seed.Find(Movement.KeyOf(a))!, Seed.Find(Movement.KeyOf(b))!);
        // The answer does not depend on the order.
        var backward = LiftInterference.Between(Seed.Find(Movement.KeyOf(b))!, Seed.Find(Movement.KeyOf(a))!);
        Assert.Equal(forward?.Level, backward?.Level);
        Assert.Equal(forward?.Reason, backward?.Reason);
        return forward;
    }

    [Theory]
    [InlineData("Front squat", "Back squat", InterferenceLevel.Strong, "same-squat")]
    [InlineData("Deadlift", "Sumo deadlift", InterferenceLevel.Strong, "same-hinge")]
    [InlineData("Strict press", "Push press", InterferenceLevel.Strong, "same-overhead-press")]
    [InlineData("Power clean", "Hang clean", InterferenceLevel.Strong, "same-clean")]
    [InlineData("Push jerk", "Split jerk", InterferenceLevel.Strong, "same-jerk")]
    [InlineData("Snatch", "Power snatch", InterferenceLevel.Strong, "same-snatch")]
    [InlineData("Back squat", "Deadlift", InterferenceLevel.Moderate, "related-squat-hinge")]
    [InlineData("Power clean", "Back squat", InterferenceLevel.Moderate, "related-squat-pull")]
    [InlineData("Hang power snatch", "Back squat", InterferenceLevel.Moderate, "related-squat-pull")]
    [InlineData("Deadlift", "Power clean", InterferenceLevel.Moderate, "related-hinge-pull")]
    [InlineData("Hip thrust", "Snatch", InterferenceLevel.Moderate, "related-hinge-pull")]
    [InlineData("Power clean", "Power snatch", InterferenceLevel.Moderate, "related-clean-snatch")]
    [InlineData("Clean and jerk", "Snatch", InterferenceLevel.Moderate, "related-clean-snatch")]
    [InlineData("Bench press", "Strict press", InterferenceLevel.Moderate, "related-press-bench")]
    public void Two_lifts_interfere_by_the_rule_of_their_patterns(string a, string b, InterferenceLevel level, string reason)
    {
        var interference = Between(a, b);

        Assert.Equal(level, interference!.Level);
        Assert.Equal(reason, interference.Reason);
    }

    // The owner's examples of #566.
    [Fact]
    public void A_lift_that_contains_a_pattern_interferes_strongly_with_that_pattern_and_names_itself()
    {
        Assert.Equal(new Interference(InterferenceLevel.Strong, "contains-squat", "Squat clean"), Between("Squat clean", "Back squat"));
        Assert.Equal(new Interference(InterferenceLevel.Strong, "contains-squat", "Snatch"), Between("Snatch", "Overhead squat"));
        Assert.Equal(new Interference(InterferenceLevel.Strong, "contains-overhead-press", "Thruster"), Between("Thruster", "Sots press"));
        Assert.Equal(new Interference(InterferenceLevel.Strong, "contains-jerk", "Clean and jerk"), Between("Clean and jerk", "Push jerk"));
    }

    [Fact]
    public void Two_contained_patterns_are_never_compared()
    {
        // A clean and a snatch both end in a squat, yet they are maxed together in competition: only their own patterns count.
        Assert.Equal(InterferenceLevel.Moderate, Between("Clean", "Snatch")!.Level);
        Assert.Equal(InterferenceLevel.Moderate, Between("Clean and jerk", "Snatch")!.Level);
        Assert.Equal(InterferenceLevel.Strong, Between("Clean", "Clean and jerk")!.Level);
    }

    [Fact]
    public void An_explicit_pair_of_the_seed_interferes_in_both_directions()
    {
        Assert.Equal(new Interference(InterferenceLevel.Strong, "leg-drive"), Between("Push press", "Push jerk"));
        Assert.Equal(new Interference(InterferenceLevel.Strong, "leg-drive"), Between("Split jerk", "Push press"));
        Assert.Equal(new Interference(InterferenceLevel.Moderate, "overhead-squat-position"), Between("Sots press", "Overhead squat"));
        Assert.Equal(new Interference(InterferenceLevel.Moderate, "overhead-squat-position"), Between("Snatch", "Sots press"));
    }

    [Theory]
    [InlineData("Bench press", "Deadlift")]
    [InlineData("Bench press", "Back squat")]
    [InlineData("Bench press", "Snatch")]
    [InlineData("Push jerk", "Back squat")]
    [InlineData("Strict press", "Deadlift")]
    [InlineData("Hip thrust", "Strict press")]
    public void Lifts_of_unrelated_patterns_interfere_with_nothing(string a, string b) => Assert.Null(Between(a, b));

    [Fact]
    public void A_lift_does_not_interfere_with_itself()
    {
        var squat = Seed.Find("back squat")!;

        Assert.Null(LiftInterference.Between(squat, squat));
    }

    [Fact]
    public void A_lift_without_a_pattern_interferes_with_nothing()
    {
        var added = new SeedMovement("Zercher squat", true, "squat", null, new MuscleLevels([], [], []));

        Assert.Null(LiftInterference.Between(added, Seed.Find("back squat")!));
        Assert.Null(LiftInterference.Between(Seed.Find("back squat")!, added));
    }

    [Fact]
    public void Every_seeded_lift_has_a_pattern_and_the_hang_clean_is_at_90_percent()
    {
        Assert.All(Seed.All.Where(m => m.IsLift), lift => Assert.NotNull(lift.Pattern));
        Assert.Equal(0.90m, Seed.Find("hang clean")!.MaxRatio);
        Assert.Equal(["squat"], Seed.Find("clean")!.Contains);
        Assert.Equal(["squat", "jerk"], Seed.Find("clean and jerk")!.Contains);
    }

    [Theory]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "pattern": "lunge", MUSCLES }""", "unknown pattern 'lunge'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "pattern": "squat", "contains": ["lunge"], MUSCLES }""", "unknown pattern 'lunge' in 'contains'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "contains": ["jerk"], MUSCLES }""", "'contains' needs a 'pattern'")]
    [InlineData("""{ "name": "Plank", "lift": false, "group": "weights", "pattern": "squat", MUSCLES }""", "only a lift has a 'pattern'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "Plonk", "level": "strong", "reason": "leg-drive" } ], MUSCLES }""", "unknown movement 'Plonk'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "Plank", "level": "strong", "reason": "leg-drive" } ], MUSCLES }, { "name": "Plank", "lift": false, "group": "weights", MUSCLES }""", "'Plank' in 'interferesWith' is not a lift")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "back squat", "level": "strong", "reason": "leg-drive" } ], MUSCLES }""", "interfering with itself")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "Front squat", "level": "strong", "reason": "leg-drive" }, { "lift": "FRONT squat", "level": "strong", "reason": "leg-drive" } ], MUSCLES }, { "name": "Front squat", "lift": true, "family": "squat", MUSCLES }""", "is listed twice in 'interferesWith'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "Front squat", "level": "huge", "reason": "leg-drive" } ], MUSCLES }, { "name": "Front squat", "lift": true, "family": "squat", MUSCLES }""", "the level of 'Front squat'")]
    [InlineData("""{ "name": "Back squat", "lift": true, "family": "squat", "interferesWith": [ { "lift": "Front squat", "level": "strong", "reason": "magic" } ], MUSCLES }, { "name": "Front squat", "lift": true, "family": "squat", MUSCLES }""", "the reason of 'Front squat'")]
    public void A_pattern_or_a_pair_that_breaks_a_rule_is_refused(string movements, string expected)
    {
        var error = Assert.Throws<InvalidCatalogueException>(() => MovementCatalogue.Parse($$"""{ "movements": [{{movements.Replace("MUSCLES", Muscles.Trim())}}] }"""));

        Assert.Contains(error.Errors, e => e.Contains(expected, StringComparison.Ordinal));
    }
}
