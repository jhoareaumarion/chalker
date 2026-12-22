using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #890, ADR 0059: the weight of a day, beside the records.
public class WeightOfDayTests
{
    private static readonly DateOnly Day = new(2026, 11, 14);
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.FromHours(1));

    private static BodyWeight Typed(decimal kg, DateOnly on) => BodyWeight.Typed(new(kg, on), Now);

    private static BodyWeight Received(decimal kg, DateTimeOffset at) => BodyWeight.Receive(new(at, kg, null, null), Now);

    [Fact]
    public void Without_a_weigh_in_in_the_window_there_is_no_weight()
    {
        Assert.Null(WeightOfDay.Of([]).On(Day));
        Assert.True(WeightOfDay.Of([]).IsEmpty);
        // The day after the window and the 8th day before it are outside.
        var weights = WeightOfDay.Of([Typed(80, Day.AddDays(1)), Typed(81, Day.AddDays(-7))]);
        Assert.Null(weights.On(Day));
    }

    [Fact]
    public void The_window_is_the_7_days_ending_on_the_day()
    {
        var weights = WeightOfDay.Of([Typed(80, Day), Typed(82, Day.AddDays(-6))]);

        Assert.Equal(81m, weights.On(Day));
        Assert.Equal(82m, weights.On(Day.AddDays(-1)));
        Assert.Equal(80m, weights.On(Day.AddDays(6)));
        Assert.Null(weights.On(Day.AddDays(7)));
    }

    [Fact]
    public void Each_day_is_averaged_first_then_the_days()
    {
        var weights = WeightOfDay.Of([
            Received(80, new(2026, 11, 14, 7, 0, 0, TimeSpan.FromHours(1))),
            Received(81, new(2026, 11, 14, 19, 0, 0, TimeSpan.FromHours(1))),
            Typed(82, Day),
            Typed(84, Day.AddDays(-2)),
        ]);

        // (81 + 84) / 2, not (80 + 81 + 82 + 84) / 4.
        Assert.Equal(82.5m, weights.On(Day));
    }

    [Fact]
    public void A_deleted_weigh_in_does_not_count()
    {
        var deleted = Received(90, new(2026, 11, 13, 7, 0, 0, TimeSpan.FromHours(1)));
        deleted.Forget(Now);

        Assert.Equal(80m, WeightOfDay.Of([deleted, Typed(80, Day)]).On(Day));
        Assert.Null(WeightOfDay.Of([deleted]).On(Day));
    }

    [Fact]
    public void A_weigh_in_counts_on_the_day_of_the_scale_s_clock_not_of_UTC()
    {
        // 00:30 in Paris on the 15th is the 14th in UTC: it is a weigh-in of the 15th.
        var weights = WeightOfDay.Of([Received(80, new(2026, 11, 15, 0, 30, 0, TimeSpan.FromHours(1)))]);

        Assert.Null(weights.On(Day));
        Assert.Equal(80m, weights.On(Day.AddDays(1)));
    }

    [Fact]
    public void The_ratio_is_the_load_over_the_weight_to_two_decimals()
    {
        Assert.Equal(1.75m, WeightOfDay.Ratio(140, 80));
        Assert.Equal(1.24m, WeightOfDay.Ratio(105, 84.5m));
        Assert.Equal(1.30m, WeightOfDay.Ratio(102.5m, 79m));
    }

    [Fact]
    public void The_curve_has_every_day_with_a_weight()
    {
        var weights = WeightOfDay.Of([Typed(80, Day), Typed(82, Day.AddDays(10))]);

        var curve = weights.Curve(Day.AddDays(-1), Day.AddDays(12));

        Assert.Equal(Day, curve[0].Day);
        // Days 7 to 9 after have no weigh-in in their window.
        Assert.Equal(7 + 3, curve.Count);
        Assert.Equal((Day.AddDays(12), 82m), curve[^1]);
        Assert.Equal(Day, weights.First);
    }
}
