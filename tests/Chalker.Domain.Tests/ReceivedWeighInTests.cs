namespace Chalker.Domain.Tests;

// #833, ADR 0058: the weigh-ins received from Withings, through Open Wearables.
public class ReceivedWeighInTests
{
    private static readonly TimeSpan Paris = TimeSpan.FromHours(1);
    private static readonly DateTimeOffset At = new(2026, 12, 3, 23, 42, 10, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Values_are_grouped_by_instant_and_rounded_to_2_decimals()
    {
        var (weighIns, outOfRange) = ReceivedWeighIn.Group(
        [
            new(At.ToOffset(Paris), ReceivedValue.Weight, 74.5249),
            new(At.ToOffset(Paris), ReceivedValue.FatMass, 11.9051),
            new(At.ToOffset(Paris), ReceivedValue.MuscleMass, 59.48),
            new(At.AddDays(1), ReceivedValue.Weight, 75),
        ]);

        Assert.Equal(0, outOfRange);
        Assert.Equal([new ReceivedWeighIn(At, 74.52m, 11.91m, 59.48m), new ReceivedWeighIn(At.AddDays(1), 75m, null, null)], weighIns);
    }

    [Fact]
    public void A_group_without_weight_is_not_a_weigh_in_and_one_out_of_bounds_is_counted()
    {
        var (weighIns, outOfRange) = ReceivedWeighIn.Group(
        [
            new(At, ReceivedValue.FatMass, 12),
            new(At.AddHours(1), ReceivedValue.Weight, 19.99),
            new(At.AddHours(2), ReceivedValue.Weight, 300.01),
            new(At.AddHours(3), ReceivedValue.Weight, 70),
            new(At.AddHours(3), ReceivedValue.MuscleMass, -1),
            new(At.AddHours(4), ReceivedValue.Weight, 70),
            new(At.AddHours(4), ReceivedValue.FatMass, 301),
        ]);

        Assert.Empty(weighIns);
        Assert.Equal(4, outOfRange);
    }

    [Fact]
    public void A_weigh_in_takes_the_wall_clock_of_the_scale_and_keeps_its_instant()
    {
        var weight = BodyWeight.Receive(new(At.ToOffset(Paris), 74.52m, 11.9m, 59.48m), Now);

        Assert.Equal((BodyWeight.Withings, At), (weight.Source, weight.SourceAt!.Value));
        Assert.Equal(TimeSpan.Zero, weight.SourceAt.Value.Offset);
        Assert.Equal((new DateOnly(2026, 12, 4), new TimeOnly(0, 42, 10)), (weight.MeasuredOn, weight.MeasuredAt));
        Assert.True(weight.Received);
        Assert.Equal(16, weight.FatPercent);
    }

    [Fact]
    public void A_correction_is_taken_and_the_same_values_change_nothing()
    {
        var weight = BodyWeight.Receive(new(At, 74.52m, 11.9m, null), Now);

        Assert.False(weight.Update(new(At, 74.52m, 11.9m, null), Now.AddHours(1)));
        Assert.Equal(Now, weight.UpdatedAt);
        Assert.True(weight.Update(new(At, 73.9m, null, 59m), Now.AddHours(1)));
        Assert.Equal((73.9m, (decimal?)null, 59m, Now.AddHours(1)), (weight.WeightKg, weight.FatMassKg, weight.MuscleMassKg, weight.UpdatedAt));
    }

    [Fact]
    public void A_weigh_in_deleted_keeps_its_instant_loses_its_values_and_is_never_received_again()
    {
        var weight = BodyWeight.Receive(new(At, 74.52m, 11.9m, 59.48m), Now);

        weight.Forget(Now);

        Assert.True(weight.Deleted);
        Assert.Equal(((decimal?)null, (decimal?)null, (decimal?)null, At), (weight.WeightKg, weight.FatMassKg, weight.MuscleMassKg, weight.SourceAt!.Value));
        Assert.False(weight.Update(new(At, 80m, 12m, 60m), Now));
        Assert.Null(weight.WeightKg);
        Assert.Null(weight.FatPercent);
    }
}
