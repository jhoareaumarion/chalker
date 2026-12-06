using System.Globalization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>A load as an athlete types it (#28, #33, #43): greater than 0 (or 0 itself where allowed), at most 500 kg, up to 2 decimals, comma or point.</summary>
public static partial class Kilograms
{
    public const decimal Max = 500m;

    public enum Problem
    {
        NotANumber,
        TooPrecise,
        OutOfRange,
    }

    /// <summary>Parses a non-blank, trimmed load. Returns the kilograms, or the problem with it.</summary>
    public static (decimal Value, Problem? Problem) Parse(string text, bool allowZero = false)
    {
        if (!Pattern().IsMatch(text))
        {
            return (0, Problem.NotANumber);
        }

        var value = decimal.Parse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (value < 0 || (value == 0 && !allowZero) || value > Max)
        {
            return (0, Problem.OutOfRange);
        }

        return decimal.Round(value, 2) != value ? (0, Problem.TooPrecise) : (value, null);
    }

    [GeneratedRegex(@"^\d{1,6}([.,]\d{1,6})?$")]
    private static partial Regex Pattern();
}
