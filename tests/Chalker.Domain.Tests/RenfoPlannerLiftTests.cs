namespace Chalker.Domain.Tests;

// #529, ADR 0046: the Renfo proposed for chosen lifts.
public class RenfoPlannerLiftTests
{
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static readonly DateOnly Today = new(2026, 12, 16);

    /// <summary>A 1RM of 100 kg on every lift.</summary>
    private static readonly Dictionary<string, decimal> Maxes = Movements.All.Where(m => m.IsLift).ToDictionary(m => Movement.KeyOf(m.Name), _ => 100m);

    private static readonly List<SeedMovement> Offered = [.. Movements.All.Where(m => m.SupportedBy.Count > 0)];

    [Fact]
    public void A_lift_with_a_recorded_1RM_opens_with_its_Force_part_then_its_supports()
    {
        var maxes = new Dictionary<string, decimal> { ["back squat"] = 105, ["front squat"] = 90 };
        var lifts = RenfoPlanner.ChooseLifts(["Back squat"], Movements)!;

        var proposal = RenfoPlanner.ForLifts(lifts, Movements, maxes, maxes, barKg: 20);

        // The mockup of #528: two flagged warm-up sets, then 4 × 3 at 85 % of 105 kg, to the nearest 2.5 kg.
        var lift = Assert.Single(proposal.Lifts);
        Assert.Equal("Back squat", lift.Lift);
        Assert.Equal(Prescription.Lift, lift.Prescription);
        Assert.Equal(
            [new(5, 52.5m, true), new(3, 72.5m, true), new(3, 90m, false), new(3, 90m, false), new(3, 90m, false), new(3, 90m, false)],
            lift.Sets);
        Assert.Equal(20, RenfoPlanner.LiftCapMinutes);
        // Its supports follow, never Front squat, of its family of variants.
        Assert.Equal("Back squat", proposal.Movements.First());
        Assert.Contains("DB Bulgarian split squat", proposal.Movements);
        Assert.DoesNotContain("Front squat", proposal.Movements);
        Assert.All(proposal.Blocks.SelectMany(b => b.Movements), m => Assert.Contains(lifts[0].SupportedBy, s => s.Movement == m));
    }

    [Fact]
    public void A_lift_with_an_estimated_1RM_is_loaded_from_the_estimate_and_a_drop_lift_takes_5_sets_of_2_at_80_percent()
    {
        var clean = Movement.Seeded("Clean", isLift: true, DateTimeOffset.UnixEpoch);
        var power = Movement.Seeded("Power clean", isLift: true, DateTimeOffset.UnixEpoch);
        var record = RepMaxRecord.Create(power.Id, new RepMaxInput.Valid(1, 68m, Today, null), DateTimeOffset.UnixEpoch);
        var estimate = OneRepMaxes.Of(clean.Id, [record], Movements.RatiosFor(clean, [clean, power]), Today)!;
        Assert.True(estimate.Converted);
        var maxes = new Dictionary<string, decimal> { ["clean"] = estimate.LoadKg, ["power clean"] = 68m };

        var lifts = RenfoPlanner.ChooseLifts(["Clean"], Movements)!;
        var proposal = RenfoPlanner.ForLifts(lifts, Movements, maxes, maxes, barKg: 20);

        // The mockup of #528: Clean ≈ 80 kg from a Power clean of 68 kg.
        var lift = Assert.Single(proposal.Lifts);
        Assert.Equal(80m, lift.OneRepMaxKg);
        Assert.Equal(Prescription.DropLift, lift.Prescription);
        Assert.Equal(
            [new(5, 40m, true), new(3, 55m, true), new(2, 65m, false), new(2, 65m, false), new(2, 65m, false), new(2, 65m, false), new(2, 65m, false)],
            lift.Sets);
        // Clean pull, its first support, at 90 % of the Clean, 85 % of that to the nearest 5 kg.
        Assert.Equal("Clean pull", proposal.Blocks[0].Movements[0]);
        Assert.Equal(Prescription.Strength, proposal.Blocks[0].Prescription);
        Assert.Equal(60m, RenfoPlanner.BarbellLoad(80m, RenfoPlanner.BarbellReferences["Clean pull"].Share, Prescription.Strength));
    }

    [Fact]
    public void Every_offered_lift_can_be_chosen_with_no_record_but_it_is_loaded_only_from_a_1RM_it_is_given()
    {
        // #681: nothing needs a record any more; the plan page gives the lift an estimate or a base.
        Assert.All(Offered.Where(m => m.IsLift), lift => Assert.NotNull(RenfoPlanner.ChooseLifts([lift.Name], Movements)));
        Assert.Throws<ArgumentException>(() => RenfoPlanner.ForLifts([Movements.Find("back squat")!], Movements, new Dictionary<string, decimal>(), new Dictionary<string, decimal>(), barKg: 20));
    }

    [Fact]
    public void The_supports_are_loaded_from_the_athletes_records_whatever_1RM_the_lift_starts_from()
    {
        // #681: a lift starting from an estimate or a base lends nothing to its supports. Barbell row is loaded from the Bench press.
        var records = new Dictionary<string, decimal> { ["deadlift"] = 130 };
        var lifts = RenfoPlanner.ChooseLifts(["Bench press", "Deadlift"], Movements)!;

        var estimated = RenfoPlanner.ForLifts(lifts, Movements, records, new Dictionary<string, decimal> { ["bench press"] = 35, ["deadlift"] = 130 }, barKg: 20);
        var other = RenfoPlanner.ForLifts(lifts, Movements, records, new Dictionary<string, decimal> { ["bench press"] = 100, ["deadlift"] = 130 }, barKg: 20);

        Assert.Equal(estimated.Blocks.Select(b => (string.Join(" + ", b.Movements), b.Prescription)), other.Blocks.Select(b => (string.Join(" + ", b.Movements), b.Prescription)));
        Assert.NotEqual(estimated.Lifts[0].Sets, other.Lifts[0].Sets);
        // Barbell row is loaded from the Bench press: with no record of it, no load, whatever the lift starts from.
        Assert.False(RenfoPlanner.CanTakeStrength(Movements.Find("barbell row")!, records));
        Assert.True(RenfoPlanner.CanTakeStrength(Movements.Find("barbell row")!, new Dictionary<string, decimal> { ["bench press"] = 35 }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Back squat,Deadlift,Bench press")] // three lifts
    [InlineData("Back squat,back squat")] // the same lift twice
    [InlineData("Romanian deadlift")] // a lift without supports is not offered
    [InlineData("Wall ball")] // not a lift
    [InlineData("Nothing such")]
    public void One_or_two_offered_lifts_can_be_chosen(string names) =>
        Assert.Null(RenfoPlanner.ChooseLifts(names.Split(',', StringSplitOptions.RemoveEmptyEntries), Movements));

    [Fact]
    public void Two_lifts_that_interfere_are_proposed_in_the_order_chosen()
    {
        var maxes = new Dictionary<string, decimal> { ["back squat"] = 105, ["deadlift"] = 130, ["bench press"] = 80 };
        var lifts = RenfoPlanner.ChooseLifts(["Back squat", "Deadlift"], Movements)!;

        var proposal = RenfoPlanner.ForLifts(lifts, Movements, maxes, maxes, barKg: 20);

        // The mockup of #528: two Force parts, then a superset of one support of each lift.
        Assert.Equal(["Back squat", "Deadlift"], proposal.Lifts.Select(l => l.Lift));
        Assert.Equal([65m, 90m, 110m, 110m, 110m, 110m], proposal.Lifts[1].Sets.Select(s => s.LoadKg));
        var part = Assert.Single(proposal.Blocks);
        Assert.Equal(["DB Bulgarian split squat", "Barbell row"], part.Movements);
        Assert.Equal(Prescription.Strength, part.Prescription);
    }

    [Fact]
    public void A_movement_that_supports_two_chosen_lifts_is_proposed_once_and_counts_for_both()
    {
        var lifts = RenfoPlanner.ChooseLifts(["Bench press", "Strict press"], Movements)!;

        var proposal = RenfoPlanner.ForLifts(lifts, Movements, Maxes, Maxes, barKg: 20);

        // Bar dip supports both; the bench family (Incline bench press) is left out for both, and DB Strict press for the press.
        var supports = proposal.Blocks.SelectMany(b => b.Movements).ToList();
        Assert.Equal(["Bar dip"], supports);
        Assert.All(lifts, lift => Assert.Contains(lift.SupportedBy, s => s.Movement == "Bar dip"));
        Assert.DoesNotContain(supports, m => m is "Incline bench press" or "DB Strict press" or "Close-grip bench press");
    }

    [Fact]
    public void Every_choice_of_lifts_gives_a_proposal_within_the_rules()
    {
        var choices = Offered.SelectMany((a, i) => Offered.Skip(i + 1).Select(b => new[] { a, b }).Prepend([a]));
        foreach (var lifts in choices)
        {
            var label = string.Join(", ", lifts.Select(l => l.Name));
            var proposal = RenfoPlanner.ForLifts(lifts, Movements, Maxes, Maxes, barKg: 20);
            var supports = proposal.Blocks.SelectMany(b => b.Movements).ToList();

            Assert.Equal(lifts.Select(l => l.Name), proposal.Lifts.Select(l => l.Lift));
            // ADR 0046: the limits count the Force parts.
            Assert.True(proposal.Lifts.Count + proposal.Blocks.Count <= RenfoPlanner.MaxBlocks, label);
            Assert.True(proposal.Movements.Count() <= RenfoPlanner.MaxMovements, label);
            Assert.Equal(supports.Distinct(), supports);
            // Each lift has a support, or a variant of one that the other lift kept (ADR 0035); none is a chosen lift or of
            // the family of variants of one, nor two of one family.
            var gestures = supports.Select(m => Movements.Find(Movement.KeyOf(m))!.Gesture).ToList();
            Assert.All(lifts, lift => Assert.True(lift.SupportedBy.Any(s => gestures.Contains(Movements.Find(Movement.KeyOf(s.Movement))!.Gesture)), label));
            Assert.Equal(gestures.Distinct(), gestures);
            Assert.DoesNotContain(gestures, g => lifts.Any(l => l.Gesture == g));
            // Every support works for strength: no type to choose.
            Assert.All(proposal.Blocks, part => Assert.All(part.Movements, m =>
                Assert.Equal(RenfoPlanner.PrescriptionOf(Movements.Find(Movement.KeyOf(m))!, RenfoType.Strength, Maxes), part.Prescription)));
            // The hour with the warm-up, unless nothing can be spared: each lift keeps one support.
            Assert.True(proposal.Seconds + RenfoPlanner.WarmupSeconds <= RenfoPlanner.MaxSeconds || supports.Count <= lifts.Length, label);
            Assert.Equal(
                proposal.Lifts.Sum(l => 120 + l.Sets.Sum(s => 30 + (s.IsWarmup ? 90 : l.Prescription.RestSeconds)))
                    + proposal.Blocks.Sum(b => 120 + (b.Prescription.Sets * ((b.Movements.Count * b.Prescription.SetSeconds) + b.Prescription.RestSeconds))),
                proposal.Seconds);
        }
    }

    [Theory]
    [InlineData(30, 20, 20)] // 15 kg at 50 %: never under the bar
    [InlineData(30, 15, 15)]
    [InlineData(101, 20, 50)] // 50.5 to the nearest 2.5 kg
    [InlineData(103, 20, 52.5)] // 51.5
    public void A_load_of_the_lift_is_to_the_nearest_2_5_kg_and_never_under_the_athletes_bar(int max, int bar, double firstSet) =>
        Assert.Equal((decimal)firstSet, RenfoPlanner.LiftPartOf(Movements.Find("deadlift")!, max, bar).Sets[0].LoadKg);

    [Fact]
    public void Only_the_supports_that_can_be_done_in_the_area_are_proposed()
    {
        // A place without dumbbells: no DB Bulgarian split squat.
        var area = new TrainingArea("garage", "Garage", ["barbell", "box", "pull-up-bar"]);
        var lifts = RenfoPlanner.ChooseLifts(["Back squat"], Movements)!;

        var proposal = RenfoPlanner.ForLifts(lifts, Movements, Maxes, Maxes, barKg: 20, at: new AreaFilter(area, (_, _) => null));

        Assert.NotEmpty(proposal.Blocks);
        Assert.All(proposal.Blocks.SelectMany(b => b.Movements), m => Assert.True(area.Allows(Movements.Find(Movement.KeyOf(m))!), m));
    }

    [Fact]
    public void The_die_draws_from_the_supports_of_the_chosen_lifts_first()
    {
        var lifts = RenfoPlanner.ChooseLifts(["Back squat"], Movements)!;

        var (names, restarted) = RenfoPlanner.AlternativesForLifts(
            "DB Bulgarian split squat", lifts, Movements, inSession: ["Back squat", "DB Bulgarian split squat", "Romanian deadlift"], drawn: [], Maxes);

        Assert.False(restarted);
        Assert.Equal(["Hip extension", "Plank"], names);
    }

    [Fact]
    public void Once_the_supports_of_the_chosen_lifts_are_drawn_the_die_goes_on_but_never_to_a_chosen_lift_or_its_family()
    {
        var lifts = RenfoPlanner.ChooseLifts(["Back squat", "Deadlift"], Movements)!;
        string[] own = ["Romanian deadlift", "Hip extension", "Plank", "Hip thrust", "Farmer carry"];

        var first = RenfoPlanner.AlternativesForLifts("DB Bulgarian split squat", lifts, Movements, ["Barbell row"], [], Maxes);
        var then = RenfoPlanner.AlternativesForLifts("DB Bulgarian split squat", lifts, Movements, ["Barbell row"], own, Maxes);

        Assert.Equal(own.Order(StringComparer.Ordinal), first.Names.Order(StringComparer.Ordinal));
        Assert.False(then.Restarted);
        Assert.NotEmpty(then.Names);
        Assert.DoesNotContain(then.Names, n => own.Contains(n) || Movements.Find(Movement.KeyOf(n))!.Gesture is "squat" or "name:deadlift" or "row");
    }
}
