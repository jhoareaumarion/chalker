using System.Globalization;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The arithmetic of the C# decimal, on which every load depends: the four operations, the remainder, both roundings and
/// the conversion from a double, on loads as the rules use them and on numbers of every size.
/// </summary>
internal sealed class Decimals : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        // A load over 1RM ratios and Epley's formula, then rounded down to a step: where doubles fall on the wrong step.
        foreach (var load in new[] { 7.5m, 20m, 52.5m, 61.25m, 100m, 137.5m, 500m })
        {
            foreach (var reps in new[] { 1, 2, 3, 5, 7, 10 })
            {
                var input = new { load, reps };
                yield return new($"Epley and back, {load.ToString(CultureInfo.InvariantCulture)} kg x {reps}", input, () => new
                {
                    max = load * (30 + reps) / 30,
                    down = Math.Floor(load * (1 + (reps / 30m)) / (1 + (reps / 30m)) / 2.5m) * 2.5m,
                    percent = 100 * load / (load * (30 + reps) / 30),
                });
            }
        }

        var random = new Random(1073);
        for (var i = 1; i <= 400; i++)
        {
            var (a, b, decimals) = (Any(random), Any(random), random.Next(0, 5));
            b = b == 0 ? 3 : b;
            yield return new($"Operations {i}", new { a, b, decimals }, () => new
            {
                plus = Try(() => a + b),
                minus = Try(() => a - b),
                times = Try(() => a * b),
                dividedBy = Try(() => a / b),
                remainder = Math.Abs(a) < 1_000_000 && Math.Abs(b) < 1_000_000 ? a % b : (decimal?)null,
                awayFromZero = Math.Round(a, decimals, MidpointRounding.AwayFromZero),
                toEven = Math.Round(a, decimals, MidpointRounding.ToEven),
                floor = Math.Floor(a),
                compared = a.CompareTo(b),
            });
        }

        foreach (var value in new[] { 0, 0.1, 0.5, 2.675, 72.35, -1.005, 1e-7, 1e-20, 1e-30, 123456789.125, 1e20, Math.Pow(0.5, 1 / 1.5), Math.Pow(0.5, 4 / 1.5), 1 / 3.0, 2 / 3.0 })
        {
            yield return new($"From the double {value.ToString("R", CultureInfo.InvariantCulture)}", new { value }, () => (decimal)value);
        }
    }

    /// <summary>Loads, whole numbers, halves to round, and numbers of up to 29 digits and 28 decimals.</summary>
    private static decimal Any(Random random) => random.Next(6) switch
    {
        0 => new decimal(Bits(random), Bits(random), Bits(random), random.Next(2) == 0, (byte)random.Next(29)),
        1 => new decimal(Bits(random), Bits(random), 0, random.Next(2) == 0, (byte)random.Next(29)),
        2 => (random.Next(-2000, 2000) * 10 + 5) / (decimal)Math.Pow(10, random.Next(1, 5)),
        3 => random.Next(1, 40),
        4 => random.Next(1, 1000) / 30m,
        _ => random.Next(50_001) / 100m,
    };

    private static int Bits(Random random) => random.Next(int.MinValue, int.MaxValue);

    /// <summary>Null when the result does not fit: the app throws then too.</summary>
    private static decimal? Try(Func<decimal> operation)
    {
        try
        {
            return operation();
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
