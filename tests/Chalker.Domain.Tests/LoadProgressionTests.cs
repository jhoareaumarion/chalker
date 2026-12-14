using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #323: the next load from what was lifted.
public sealed class LoadProgressionTests
{
    private static readonly Guid Row = Guid.NewGuid();

    [Theory]
    [InlineData(15, 45)] // every set at the top of the target
    [InlineData(13, 40)]
    [InlineData(11, 35)] // short of the target
    public void A_barbell_load_moves_by_5_kg_with_the_reps_reached(int reps, double next) =>
        Assert.Equal(((decimal)next, false), LoadProgression.Next([Done(Row, "40", reps)], Row, null, barbell: true));

    [Theory]
    [InlineData(15, 15.0)]
    [InlineData(11, 10.0)]
    public void A_bell_load_moves_to_the_next_standard_one(int reps, double next) =>
        Assert.Equal(((decimal)next, true), LoadProgression.Next([Done(Row, "12.5", reps, pair: true)], Row, StandardKind.Dumbbell, barbell: false));

    [Fact]
    public void A_barbell_never_goes_under_the_empty_bar() =>
        Assert.Equal((20m, false), LoadProgression.Next([Done(Row, "20", 8)], Row, null, barbell: true));

    [Fact]
    public void A_set_skipped_keeps_the_load_even_with_the_others_at_the_top() =>
        Assert.Equal((40m, false), LoadProgression.Next([Done(Row, "40", 15, skipped: 1)], Row, null, barbell: true));

    [Fact]
    public void The_most_recent_session_that_tells_of_the_movement_counts()
    {
        var other = Done(Guid.NewGuid(), "90", 15);

        Assert.Equal((40m, false), LoadProgression.Next([other, Done(Row, "40", 12), Done(Row, "60", 12)], Row, null, barbell: true));
        Assert.Null(LoadProgression.Next([other], Row, null, barbell: true));
    }

    /// <summary>A plan of 3 sets of 12 at a load, done with these reps, the last sets skipped.</summary>
    private static Session Done(Guid movement, string load, int reps, bool pair = false, int skipped = 0)
    {
        var now = new DateTime(2026, 12, 14, 18, 0, 0);
        var part = new PartFields(PartType.Accessory, null, Times: "3", Movements:
            [new LineFields(movement, "12", [new QuantityFields("kg", load, pair)])]);
        var plan = Session.Create(SessionInput.Validate(now.AddDays(1), null, [part], now, planned: true).Value!, DateTimeOffset.UnixEpoch);
        var results = Enumerable.Range(0, 3 - skipped).ToDictionary(i => i, _ => new RunResult(reps, decimal.Parse(load, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(SessionRun.Finish(plan, results, now, DateTimeOffset.UnixEpoch));
        return plan;
    }
}
