namespace Chalker.Domain.Tests;

// #681, ADR 0046: the 1RM a Renfo for a lift starts from: an own record, else an estimate, else a base.
public class LiftStartTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static readonly DateOnly Today = new(2026, 12, 18);

    private static readonly List<Movement> Lifts = [.. Catalogue.All.Where(m => m.IsLift).Select(m => Movement.Seeded(m.Name, isLift: true, DateTimeOffset.UnixEpoch))];

    private static Movement Lift(string name) => Lifts.Single(m => m.NameKey == Movement.KeyOf(name));

    private static RepMaxRecord Record(string lift, int reps, decimal kg) =>
        RepMaxRecord.Create(Lift(lift).Id, new RepMaxInput.Valid(reps, kg, Today, null), DateTimeOffset.UnixEpoch);

    private static LiftStartMax Start(string lift, Sex? sex, params RepMaxRecord[] records) =>
        LiftStart.Of(Lift(lift), Lifts, records, Catalogue, Today, sex)!;

    [Fact]
    public void Every_lift_offered_for_a_Renfo_has_a_base_in_both_columns()
    {
        var offered = Catalogue.All.Where(m => m.IsLift && m.SupportedBy.Count > 0).ToList();

        Assert.NotEmpty(offered);
        foreach (var lift in offered)
        {
            Assert.True(LiftStart.Base(Movement.KeyOf(lift.Name), Sex.Men) > 0, $"{lift.Name} has no base for Homme");
            Assert.True(LiftStart.Base(Movement.KeyOf(lift.Name), Sex.Women) > 0, $"{lift.Name} has no base for Femme");
            Assert.NotNull(Start(lift.Name, null));
        }
    }

    [Theory]
    [InlineData("Deadlift", 50, 35)]
    [InlineData("Sumo deadlift", 50, 35)]
    [InlineData("Back squat", 40, 25)]
    [InlineData("Front squat", 35, 20)]
    [InlineData("Bench press", 35, 20)]
    [InlineData("Push press", 30, 20)]
    [InlineData("Push jerk", 30, 20)]
    [InlineData("Split jerk", 30, 20)]
    [InlineData("Clean", 30, 20)]
    [InlineData("Squat clean", 30, 20)]
    [InlineData("Power clean", 30, 20)]
    [InlineData("Clean and jerk", 30, 20)]
    [InlineData("Strict press", 25, 17.5)]
    [InlineData("Snatch", 25, 17.5)]
    [InlineData("Power snatch", 25, 17.5)]
    public void The_bases_are_those_of_the_owner(string lift, double men, double women)
    {
        Assert.Equal((decimal)men, LiftStart.Base(Movement.KeyOf(lift), Sex.Men));
        Assert.Equal((decimal)women, LiftStart.Base(Movement.KeyOf(lift), Sex.Women));
    }

    [Fact]
    public void Without_a_choice_of_sex_the_Femme_column_applies()
    {
        Assert.Equal(25m, Start("Back squat", null).LoadKg);
        Assert.Equal(40m, Start("Back squat", Sex.Men).LoadKg);
        Assert.Equal(25m, Start("Back squat", Sex.Women).LoadKg);
        Assert.Equal(LiftStartKind.Base, Start("Back squat", null).Kind);
    }

    [Fact]
    public void A_lift_without_a_PR_is_estimated_from_the_lift_the_PR_session_uses()
    {
        // The Deadlift from a Back squat of 105 kg: 105 × 1.15 = 120.75, rounded down to 2.5 kg.
        var start = Start("Deadlift", Sex.Men, Record("Back squat", 1, 105));

        Assert.Equal(LiftStartKind.Estimate, start.Kind);
        Assert.Equal(120m, start.LoadKg);
        Assert.Equal("Back squat", start.From);
        Assert.False(start.IsRecord);
    }

    [Fact]
    public void A_lift_of_the_same_family_is_an_estimate_of_the_PR_session_never_a_converted_record()
    {
        // 67.5 kg × the ratio of Clean to Power clean is 79.4 kg, rounded down to 2.5 kg: not the 79.5 kg of ADR 0020.
        var start = Start("Clean", Sex.Men, Record("Power clean", 1, 67.5m));

        Assert.Equal((LiftStartKind.Estimate, 77.5m, "Power clean"), (start.Kind, start.LoadKg, start.From));
        Assert.Null(start.Own);
    }

    [Fact]
    public void Every_offered_lift_without_a_record_starts_from_what_the_PR_session_estimates_else_from_its_base()
    {
        RepMaxRecord[] records = [Record("Back squat", 1, 105), Record("Power clean", 1, 67.5m), Record("Push press", 3, 60), Record("Snatch", 1, 60)];
        var owned = records.Select(r => r.MovementId).ToHashSet();
        var withEstimate = 0;

        foreach (var seed in Catalogue.All.Where(m => m.IsLift && m.SupportedBy.Count > 0))
        {
            var lift = Lift(seed.Name);
            var start = LiftStart.Of(lift, Lifts, records, Catalogue, Today, Sex.Women)!;
            if (owned.Contains(lift.Id))
            {
                Assert.Equal(LiftStartKind.Own, start.Kind);
                continue;
            }

            if (LiftEstimates.Of(lift, 1, Lifts, records, Catalogue, Today) is { } estimate)
            {
                withEstimate++;
                Assert.Equal((LiftStartKind.Estimate, estimate.LoadKg, estimate.From.Name), (start.Kind, start.LoadKg, start.From));
            }
            else
            {
                Assert.Equal((LiftStartKind.Base, LiftStart.Base(Movement.KeyOf(seed.Name), Sex.Women)!.Value), (start.Kind, start.LoadKg));
            }
        }

        Assert.True(withEstimate >= 3);
    }

    [Fact]
    public void An_own_record_wins_over_an_estimate_and_an_estimate_over_the_base()
    {
        var squat = Record("Back squat", 1, 105);

        var own = Start("Deadlift", Sex.Men, squat, Record("Deadlift", 1, 130));
        var estimate = Start("Deadlift", Sex.Men, squat);
        var @base = Start("Deadlift", Sex.Men);

        Assert.Equal((LiftStartKind.Own, 130m), (own.Kind, own.LoadKg));
        Assert.True(own.IsRecord);
        Assert.Equal(LiftStartKind.Estimate, estimate.Kind);
        Assert.Equal((LiftStartKind.Base, 50m), (@base.Kind, @base.LoadKg));
    }

    [Fact]
    public void A_lift_with_no_link_to_the_records_starts_from_its_base()
    {
        // A Back squat says nothing of a Bench press.
        var start = Start("Bench press", Sex.Women, Record("Back squat", 1, 105));

        Assert.Equal((LiftStartKind.Base, 20m), (start.Kind, start.LoadKg));
        Assert.Null(start.Own);
    }

    [Theory]
    [InlineData("Bench press", 20, 20, 20)] // 85 % of 20 kg is 17 kg: the first sets are the bar
    [InlineData("Bench press", 35, 20, 30)] // 85 % of 35 kg is 29.75 kg, to the nearest 2.5 kg
    [InlineData("Deadlift", 50, 20, 42.5)] // 42.5 kg
    [InlineData("Snatch", 17.5, 15, 15)] // 80 % of 17.5 kg is 14 kg, to the nearest 2.5 kg: 15 kg, over a bar of 15 kg
    public void The_first_sets_of_a_base_are_to_the_nearest_2_5_kg_and_never_under_the_bar(string lift, double baseKg, int bar, double working)
    {
        var part = RenfoPlanner.LiftPartOf(Catalogue.Find(Movement.KeyOf(lift))!, (decimal)baseKg, bar);

        Assert.Equal((decimal)working, part.Sets[^1].LoadKg);
        Assert.All(part.Sets, s => Assert.True(s.LoadKg >= bar));
    }
}
