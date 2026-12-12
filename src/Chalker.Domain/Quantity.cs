using System.Globalization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>The unit of a quantity on a movement line (#92). Stored as text: <c>kg</c>, <c>cal</c>, <c>cal/h</c>, <c>m</c>, <c>cm</c>, <c>s</c>, <c>min</c>.</summary>
public enum QuantityUnit
{
    Kg,
    Cal,
    CalPerHour,
    M,
    Cm,
    Second,
    Minute,
}

/// <summary>The rules of a quantity's unit and value (#92), as an athlete types them.</summary>
public static partial class Quantity
{
    /// <summary>The units in the order the form offers them, with their stored and displayed code.</summary>
    public static readonly IReadOnlyList<(QuantityUnit Unit, string Code)> Units =
    [
        (QuantityUnit.Kg, "kg"),
        (QuantityUnit.Cal, "cal"),
        (QuantityUnit.CalPerHour, "cal/h"),
        (QuantityUnit.M, "m"),
        (QuantityUnit.Cm, "cm"),
        (QuantityUnit.Second, "s"),
        (QuantityUnit.Minute, "min"),
    ];

    /// <summary>The largest value a unit takes: 500 kg as everywhere in the app, 200 cm, else what the column holds.</summary>
    public static decimal Max(QuantityUnit unit) => unit switch
    {
        QuantityUnit.Kg => Kilograms.Max,
        QuantityUnit.Cm => 200m,
        _ => 99999.99m,
    };

    public static string Code(QuantityUnit unit) => Units.First(u => u.Unit == unit).Code;

    public static QuantityUnit? FromCode(string? code) => Units.FirstOrDefault(u => u.Code == code) is { Code: not null } found ? found.Unit : null;

    /// <summary>
    /// Parses a non-blank value: greater than 0, at most <see cref="Max"/>, up to 2 decimals, comma or point; spaces
    /// between thousands are ignored. Returns the value, or the problem with it.
    /// </summary>
    public static (decimal Value, Kilograms.Problem? Problem) Parse(string text, QuantityUnit unit)
    {
        var compact = text.Replace(" ", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        if (!Pattern().IsMatch(compact))
        {
            return (0, Kilograms.Problem.NotANumber);
        }

        var value = decimal.Parse(compact.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (value <= 0 || value > Max(unit))
        {
            return (0, Kilograms.Problem.OutOfRange);
        }

        return decimal.Round(value, 2) != value ? (0, Kilograms.Problem.TooPrecise) : (value, null);
    }

    [GeneratedRegex(@"^\d{1,6}([.,]\d{1,6})?$")]
    private static partial Regex Pattern();
}
