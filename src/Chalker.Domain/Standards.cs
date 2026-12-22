namespace Chalker.Domain;

/// <summary>Which standard list a quantity of a movement uses (#97).</summary>
public enum StandardKind
{
    Box,
    Dumbbell,
    Kettlebell,
}

/// <summary>
/// The standard box heights and bell weights of the box (#97, ADR 0016): constants changed by a pull request. A line
/// stores the number chosen, so changing a list changes no logged session.
/// </summary>
public static class Standards
{
    public static readonly IReadOnlyList<decimal> BoxCm = [50m, 60m, 75m];

    public static readonly IReadOnlyList<decimal> DumbbellKg = [10m, 12.5m, 15m, 17.5m, 20m, 22.5m];

    public static readonly IReadOnlyList<decimal> KettlebellKg = [4m, 8m, 12m, 16m, 20m, 24m, 32m];

    /// <summary>The defaults until an athlete chooses others (#97, #98).</summary>
    public const decimal DefaultBoxCm = 60m;

    public const decimal DefaultDumbbellKg = 12.5m;

    public const decimal DefaultKettlebellKg = 12m;

    public static IReadOnlyList<decimal> Values(StandardKind kind) => kind switch
    {
        StandardKind.Box => BoxCm,
        StandardKind.Dumbbell => DumbbellKg,
        _ => KettlebellKg,
    };

    /// <summary>
    /// The list a quantity takes, from the movement's implements and the unit: cm on a box movement, kg on a dumbbell
    /// or kettlebell movement; null when the value is typed (#92).
    /// </summary>
    public static StandardKind? For(IReadOnlyList<string>? implements, QuantityUnit? unit) => (unit, implements) switch
    {
        (QuantityUnit.Cm, { } i) when i.Contains("box") => StandardKind.Box,
        (QuantityUnit.Kg, { } i) when i.Contains("dumbbell") => StandardKind.Dumbbell,
        (QuantityUnit.Kg, { } i) when i.Contains("kettlebell") => StandardKind.Kettlebell,
        _ => null,
    };
}
