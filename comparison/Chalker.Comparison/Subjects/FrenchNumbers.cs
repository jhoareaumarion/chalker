using System.Globalization;

namespace Chalker.Comparison.Subjects;

/// <summary>A decimal as the pages write it, in each of their formats.</summary>
internal sealed class FrenchNumbers : Subject
{
    private static readonly string[] Formats = ["0.##", "#,0.##", "0", "N0", "0.0", "0.00"];

    protected override IEnumerable<Case> Cases()
    {
        decimal[] values = [0m, 0.004m, 0.005m, 0.045m, 0.05m, 0.5m, 0.995m, 1m, 1.5m, 2.5m, 2.25m, 9.95m, 9.995m, 12.345m, 22.5m, 99.5m, 100m, 102.50m, 999.5m, 999.995m, 1000m, 1234.5m, 99999.99m, 123456.789m, 1234567.891m];
        foreach (var value in values.Concat(values.Where(v => v != 0).Select(v => -v)))
        {
            yield return new(value.ToString("0.###", CultureInfo.InvariantCulture), new { value, formats = Formats }, () => Formats.Select(f => value.ToString(f, CultureInfo.CurrentCulture)));
        }
    }
}
