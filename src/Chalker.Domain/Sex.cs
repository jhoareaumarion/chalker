namespace Chalker.Domain;

/// <summary>
/// The athlete's sex, « Homme » or « Femme » (#707, ADR 0047). A plain profile field; the benchmarks use it to pick the
/// column of a prescribed load that applies (<see cref="BenchmarkLoad.For"/>).
/// </summary>
public enum Sex
{
    Women,
    Men,
}

/// <summary>The form and column value of a <see cref="Sex"/>: <c>women</c> or <c>men</c>.</summary>
public static class SexKey
{
    public static string Of(Sex sex) => sex == Sex.Men ? "men" : "women";

    /// <summary>The sex a key names; false for anything else.</summary>
    public static bool TryParse(string? key, out Sex sex)
    {
        sex = key == "men" ? Sex.Men : Sex.Women;
        return key is "men" or "women";
    }
}
