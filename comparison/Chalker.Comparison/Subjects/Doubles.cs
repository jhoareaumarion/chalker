using System.Globalization;

namespace Chalker.Comparison.Subjects;

/// <summary>Math.Round on a double, both ways: JavaScript's Math.round is neither.</summary>
internal sealed class Doubles : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var value in new[] { 0, 0.4, 0.5, 0.49999999999999994, 1.5, 2.5, 3.5, 1234.5, 1e15 + 0.5, 4503599627370497.5 })
        {
            foreach (var signed in value == 0 ? new[] { value } : [value, -value])
            {
                yield return new($"Round {signed.ToString("R", CultureInfo.InvariantCulture)}", new { value = signed }, () => new
                {
                    awayFromZero = Math.Round(signed, MidpointRounding.AwayFromZero) + 0,
                    toEven = Math.Round(signed, MidpointRounding.ToEven) + 0,
                });
            }
        }
    }
}
