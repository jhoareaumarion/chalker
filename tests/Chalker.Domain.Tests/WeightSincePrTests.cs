using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #891, ADR 0059: the weight at a PR and today, and the best ratio at today's weight.
public class WeightSincePrTests
{
    private static readonly DateOnly Then = new(2026, 4, 12);
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.FromHours(1));
    private static readonly Guid Lift = Guid.NewGuid();

    private static BodyWeight Weighed(decimal kg, DateOnly on) => BodyWeight.Typed(new(kg, on), Now);

    private static RepMaxRecord Record(decimal kg, DateOnly on) => RepMaxRecord.Create(Lift, new RepMaxInput.Valid(1, kg, on, null), Now);

    [Theory]
    [InlineData(784, true)]
    [InlineData(816, true)]
    [InlineData(785, false)]
    [InlineData(815, false)]
    [InlineData(800, false)]
    public void It_is_said_from_2_percent_of_the_weight_at_the_PR(int todayTenths, bool said)
    {
        // In tenths: an attribute holds no decimal, and a double is not exact.
        var pr = Record(140, Then);

        var line = WeightSincePr.Of(WeightOfDay.Of([Weighed(80, Then), Weighed(todayTenths / 10m, Today)]), pr, [pr], Today);

        Assert.Equal(said, line is not null);
    }

    [Fact]
    public void Nothing_is_said_without_a_weight_at_either_date()
    {
        var pr = Record(140, Then);

        Assert.Null(WeightSincePr.Of(WeightOfDay.Of([Weighed(70, Today)]), pr, [pr], Today));
        Assert.Null(WeightSincePr.Of(WeightOfDay.Of([Weighed(80, Then), Weighed(70, Today.AddDays(-7))]), pr, [pr], Today));
    }

    [Theory]
    // 1.30 × 82.3 = 106.99; 1.30 × 82.5 = 107.25, halfway, goes up; 1.30 × 82.6 = 107.38; 1.30 × 82.9 = 107.77.
    [InlineData(823, 1070)]
    [InlineData(825, 1075)]
    [InlineData(826, 1075)]
    [InlineData(829, 1080)]
    public void The_best_ratio_is_given_in_kilos_at_today_s_weight_to_the_nearest_half(int todayTenths, int kgTenths)
    {
        var today = todayTenths / 10m;
        var best = Record(104, new(2026, 6, 20));
        var pr = Record(105, Then);
        var weights = WeightOfDay.Of([Weighed(90, Then), Weighed(80, best.PerformedOn), Weighed(today, Today)]);

        var line = WeightSincePr.Of(weights, pr, [pr, best, Record(150, new(2025, 1, 1))], Today)!;

        Assert.Equal((best, 1.30m, kgTenths / 10m), (line.Best, line.BestRatio, line.BestAtTodayKg));
    }
}
