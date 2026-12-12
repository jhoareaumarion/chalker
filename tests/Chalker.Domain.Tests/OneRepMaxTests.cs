namespace Chalker.Domain.Tests;

// ADR 0020, part A: one estimate of the 1RM, and the effort of a set against it.
public class OneRepMaxTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly DateOnly Today = new(2026, 12, 12);

    private static readonly Movement Clean = Lift("Clean");
    private static readonly Movement PowerClean = Lift("Power clean");
    private static readonly Movement MuscleClean = Lift("Muscle clean");
    private static readonly Movement Snatch = Lift("Snatch");
    private static readonly Movement[] Lifts = [Clean, PowerClean, MuscleClean, Snatch];

    [Fact]
    public void A_recorded_1RM_wins_over_a_3RM_and_a_5RM()
    {
        var max = Of(PowerClean, Record(PowerClean, 5, 70), Record(PowerClean, 3, 70), Record(PowerClean, 1, 65))!;

        Assert.Equal((65m, OneRepMaxSource.Recorded, false), (max.LoadKg, max.Source, max.Converted));
    }

    [Theory]
    [InlineData(3, 64.8, OneRepMaxSource.FromThreeRepMax)]
    [InlineData(5, 69, OneRepMaxSource.FromFiveRepMax)]
    public void Without_a_1RM_it_is_estimated_from_the_PR(int reps, double expected, OneRepMaxSource source)
    {
        var max = Of(PowerClean, Record(PowerClean, reps, 50), Record(PowerClean, reps, 60))!;

        Assert.Equal((Math.Round((decimal)expected, 2), source, 60m), (max.LoadKg, max.Source, max.Record.LoadKg));
    }

    [Fact]
    public void A_record_after_the_date_does_not_count()
    {
        Assert.Null(Of(PowerClean, Record(PowerClean, 3, 60, Today.AddDays(1))));
        Assert.NotNull(Of(PowerClean, Record(PowerClean, 3, 60, Today)));
    }

    [Fact]
    public void A_lift_without_a_record_is_converted_from_its_family()
    {
        var max = Of(MuscleClean, Record(PowerClean, 3, 60))!;

        Assert.True(max.Converted);
        Assert.Equal(PowerClean.Id, max.Record.MovementId);
        Assert.Equal(64.8m * 0.60m / 0.85m, max.LoadKg);
    }

    [Fact]
    public void The_most_recent_related_record_is_converted_and_an_own_record_wins_over_it()
    {
        var older = Record(Clean, 1, 100, Today.AddDays(-30));
        var newer = Record(PowerClean, 1, 68, Today.AddDays(-1));

        Assert.Equal(68m * 0.60m / 0.85m, Of(MuscleClean, older, newer)!.LoadKg);
        Assert.Equal(40m, Of(MuscleClean, older, newer, Record(MuscleClean, 1, 40, Today.AddDays(-90)))!.LoadKg);
    }

    [Fact]
    public void Another_family_gives_nothing()
    {
        Assert.Null(Of(Snatch, Record(Clean, 1, 100)));
        Assert.Null(Of(MuscleClean, Record(Snatch, 1, 100)));
    }

    [Theory]
    [InlineData(12, 30, 45, 3)]
    [InlineData(12, 25, 70, 42)]
    [InlineData(1, 100, 100, 0)]
    [InlineData(5, 110, 100, 0)]
    [InlineData(20, 50, 100, 10)]
    public void The_reserve_is_the_possible_reps_minus_the_reps_done(int reps, decimal load, decimal max, int expected) =>
        Assert.Equal(expected, SetEffort.RepsInReserve(reps, load, Max(max)));

    [Fact]
    public void Without_a_load_there_is_no_effort()
    {
        Assert.Null(SetEffort.RepsInReserve(5, 0, Max(100)));
        Assert.Null(SetEffort.PercentOfMax(0, Max(100)));
        Assert.Equal(25m, SetEffort.PercentOfMax(25, Max(100)));
    }

    private static OneRepMax? Of(Movement lift, params RepMaxRecord[] records) =>
        OneRepMaxes.Of(lift.Id, records, Catalogue.RatiosFor(lift, Lifts), Today);

    private static OneRepMax Max(decimal load) => new(load, OneRepMaxSource.Recorded, Record(Clean, 1, load), false);

    private static Movement Lift(string name) => Movement.Seeded(name, isLift: true, DateTimeOffset.UnixEpoch);

    private static RepMaxRecord Record(Movement lift, int reps, decimal load, DateOnly? date = null) =>
        RepMaxRecord.Create(lift.Id, new RepMaxInput.Valid(reps, load, date ?? Today, null), DateTimeOffset.UnixEpoch);
}
