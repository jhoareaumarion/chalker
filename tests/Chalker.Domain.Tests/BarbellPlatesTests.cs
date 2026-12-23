namespace Chalker.Domain.Tests;

// #333: the plates to put on the bar, and the fewest to take out.
public class BarbellPlatesTests
{
    [Theory]
    [InlineData("70", "20", "20 5")]
    [InlineData("80", "20", "20 10")]
    [InlineData("72.5", "20", "20 5 1.25")]
    [InlineData("60", "15", "20 2.5")]
    [InlineData("20", "20", "")]
    public void A_load_takes_the_fewest_plates_a_side(string load, string bar, string plates) =>
        Assert.Equal(Kg(plates), BarbellPlates.Side(D(load), D(bar), []));

    [Theory]
    [InlineData("12.5", "20")]
    [InlineData("71", "20")]
    [InlineData("20", "15.5")]
    public void A_load_under_the_bar_or_between_two_plates_is_not_made(string load, string bar)
    {
        Assert.False(BarbellPlates.Makes(D(load), D(bar)));
        Assert.Null(BarbellPlates.Side(D(load), D(bar), []));
    }

    // 10, 15 and 25 kg a side: load by load it would take 20 and 5 too, one set of two plates makes all three.
    [Fact]
    public void The_fewest_plates_to_take_out_make_every_load()
    {
        var takenOut = BarbellPlates.Fewest([40, 50, 70, 50, 71, 12.5m, 20], 20);

        Assert.Equal(Kg("15 10"), takenOut);
        Assert.Equal(Kg("15 10"), BarbellPlates.Side(70, 20, takenOut));
        Assert.Equal(Kg("15"), BarbellPlates.Side(50, 20, takenOut));
        Assert.Equal(Kg("15 10"), BarbellPlates.Used([40, 50], 20, takenOut));
        // A load corrected to one they do not make takes what it needs.
        Assert.Equal(Kg("20"), BarbellPlates.Side(60, 20, takenOut));
    }

    [Fact]
    public void Two_plates_of_one_size_are_taken_out_when_a_load_needs_both() =>
        Assert.Equal(Kg("20 20"), BarbellPlates.Fewest([60, 100], 20));

    [Fact]
    public void Nothing_is_taken_out_for_the_bar_alone() => Assert.Empty(BarbellPlates.Fewest([20, 10], 20));

    // The heaviest loads an athlete can enter, spread out: still found.
    [Fact]
    public void Heavy_and_many_loads_are_still_solved()
    {
        decimal[] loads = [.. Enumerable.Range(0, 30).Select(i => 500m - (i * 12.5m))];

        var takenOut = BarbellPlates.Fewest(loads, 20);

        Assert.All(loads, l => Assert.Equal((l - 20) / 2, BarbellPlates.Side(l, 20, takenOut)!.Sum()));
    }

    private static decimal D(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static decimal[] Kg(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(D)];
}
