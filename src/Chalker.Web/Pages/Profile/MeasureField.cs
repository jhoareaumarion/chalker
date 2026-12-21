namespace Chalker.Web.Pages.Profile;

/// <summary>
/// A height or a weight to give (#828, ADR 0057): a field to type, which the script (wheel.js) replaces with the wheel.
/// </summary>
/// <param name="Key">« Height » or « Weight »: the name of the field and the start of its texts.</param>
/// <param name="Value">As typed or saved; empty when there is none.</param>
/// <param name="Start">Where the wheel starts without a value.</param>
/// <param name="Tiles">Values in one tap above the wheel, for a first weight, which may be far from the start.</param>
/// <param name="HideLabel">The name is already on screen, on the row that opens the wheel (_MeasureRow.cshtml).</param>
internal sealed record MeasureField(string Key, string? Value, int Min, int Max, int Start, string? Error = null, IReadOnlyList<int>? Tiles = null, bool HideLabel = false)
{
    private static readonly int[] FirstWeights = [50, 60, 70, 80, 90, 100, 110, 120];

    public string Id => Key.ToLowerInvariant();

    /// <summary>The height by whole centimetres, the weight by tenths of a kilo.</summary>
    public bool Tenths => Key == "Weight";

    public static MeasureField Height(string? value, string? error = null) =>
        new("Height", value, Domain.Athlete.MinHeightCm, Domain.Athlete.MaxHeightCm, 170, error);

    /// <param name="first">No weight was given yet: nothing says where the wheel should start.</param>
    public static MeasureField Weight(string? value, bool first, string? error = null) =>
        new("Weight", value, Domain.BodyWeightInput.MinKg, Domain.BodyWeightInput.MaxKg, 70, error, first ? FirstWeights : null);

    /// <summary>A weight as it is written in a field or a list: « 74,5 », « 75 », « 74,52 » for a received one; empty for none.</summary>
    public static string Kg(decimal? kg) => kg?.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture) ?? "";
}
