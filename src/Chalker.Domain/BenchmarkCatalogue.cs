using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>The three versions of a benchmark (ADR 0047). Stored as text: <c>rx</c>, <c>scaled</c>, <c>beginner</c>.</summary>
public enum BenchmarkLevel
{
    Rx,
    Scaled,
    Beginner,
}

/// <summary>Which column of a prescribed load applies to an athlete (ADR 0047): their « Homme » / « Femme » choice (#624).</summary>
public enum BenchmarkLoads
{
    Women,
    Men,
}

/// <summary>The form and column value of a <see cref="BenchmarkLoads"/>: <c>women</c> or <c>men</c>.</summary>
public static class BenchmarkLoadsKey
{
    public static string Of(BenchmarkLoads loads) => loads == BenchmarkLoads.Men ? "men" : "women";

    /// <summary>The loads a key names; false for anything else.</summary>
    public static bool TryParse(string? key, out BenchmarkLoads loads)
    {
        loads = key == "men" ? BenchmarkLoads.Men : BenchmarkLoads.Women;
        return key is "men" or "women";
    }
}

/// <summary>A load prescribed for women and for men, in kg (ADR 0047).</summary>
public sealed record BenchmarkLoad(decimal MenKg, decimal WomenKg)
{
    /// <summary>The load of the column the athlete follows.</summary>
    public decimal For(BenchmarkLoads loads) => loads == BenchmarkLoads.Men ? MenKg : WomenKg;
}

/// <summary>
/// A movement line of a version (ADR 0015, 0019): a catalogue movement and its sets, each with the reps of
/// <see cref="Reps"/> (null for a set without reps, such as a run), the same <see cref="Load"/> and the same other
/// <see cref="Quantities"/>. A rep scheme such as 21-15-9 is one set per round.
/// </summary>
public sealed record BenchmarkLine(string Movement, IReadOnlyList<int?> Reps, BenchmarkLoad? Load, IReadOnlyList<(QuantityUnit Unit, decimal Value)> Quantities)
{
    public int Sets => Reps.Count;
}

/// <summary>
/// One version of a benchmark: a fixed prescription in the fields of the session form (ADR 0047). Only the parameters
/// of the benchmark's type are set: <see cref="DurationSeconds"/> for an AMRAP, <see cref="TimeCapSeconds"/> for a For
/// Time, <see cref="IntervalSeconds"/> and <see cref="IntervalCount"/> for an EMOM. The part is done once (<c>times</c>
/// = 1). <see cref="Description"/> holds what the fields cannot (a target height, a vest), in French, and fills the
/// part's text. An EMOM's lines are what is done in each interval.
/// </summary>
public sealed record BenchmarkVersion(
    BenchmarkLevel Level,
    string? Description,
    int? DurationSeconds,
    int? TimeCapSeconds,
    int? IntervalSeconds,
    int? IntervalCount,
    IReadOnlyList<BenchmarkLine> Lines);

/// <summary>A seeded WOD in three versions (ADR 0047). <see cref="Key"/> is permanent; <see cref="Name"/> is not translated.</summary>
public sealed record Benchmark(string Key, string Name, PartType Type, IReadOnlyList<BenchmarkVersion> Versions)
{
    /// <summary>The version of this level; every benchmark has the three.</summary>
    public BenchmarkVersion Version(BenchmarkLevel level) => Versions.First(v => v.Level == level);

    /// <summary>Whether a part is of this benchmark's type, and so can be an attempt of it.</summary>
    public bool Fits(SessionPart part) => (Type, part) switch
    {
        (PartType.Amrap, AmrapPart) or (PartType.ForTime, ForTimePart) or (PartType.Emom, EmomPart) => true,
        _ => false,
    };
}

/// <summary>
/// The benchmarks, loaded from <c>seed/benchmarks.json</c> at startup and held in memory (ADR 0047, ADR 0007). Shared by
/// every athlete; never copied to the database: a part names its benchmark by key and version.
/// </summary>
public sealed partial class BenchmarkCatalogue
{
    /// <summary>The stored codes of the levels, in the order of <see cref="BenchmarkLevel"/>.</summary>
    public static readonly IReadOnlyList<(BenchmarkLevel Level, string Code)> Levels =
        [(BenchmarkLevel.Rx, "rx"), (BenchmarkLevel.Scaled, "scaled"), (BenchmarkLevel.Beginner, "beginner")];

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
    };

    private static readonly Dictionary<string, PartType> Types = new(StringComparer.Ordinal)
    {
        ["amrap"] = PartType.Amrap,
        ["for_time"] = PartType.ForTime,
        ["emom"] = PartType.Emom,
    };

    private readonly Dictionary<string, Benchmark> _byKey;

    private BenchmarkCatalogue(IReadOnlyList<Benchmark> benchmarks)
    {
        All = benchmarks;
        _byKey = benchmarks.ToDictionary(b => b.Key, StringComparer.Ordinal);
    }

    /// <summary>The benchmarks in the order of the file.</summary>
    public IReadOnlyList<Benchmark> All { get; }

    /// <summary>The benchmark with this key, if any: a key removed from the file counts as none.</summary>
    public Benchmark? Find(string? key) => key is null ? null : _byKey.GetValueOrDefault(key);

    public static string Code(BenchmarkLevel level) => Levels.First(l => l.Level == level).Code;

    public static BenchmarkLevel? LevelFromCode(string? code) => Levels.FirstOrDefault(l => l.Code == code) is { Code: not null } found ? found.Level : null;

    /// <summary>
    /// Reads and validates the seed file against the movement catalogue. Throws <see cref="InvalidCatalogueException"/>
    /// listing every problem.
    /// </summary>
    public static BenchmarkCatalogue Parse(string json, MovementCatalogue movements)
    {
        SeedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SeedFile>(json, Json);
        }
        catch (JsonException e)
        {
            throw new InvalidCatalogueException("benchmark", [$"The file is not valid: {e.Message}"]);
        }

        var errors = new List<string>();
        var benchmarks = new List<Benchmark>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in file?.Benchmarks ?? [])
        {
            var label = $"'{entry.Key}'";
            if (entry.Key is null || !Slug().IsMatch(entry.Key))
            {
                errors.Add($"{label}: a key is a lower-case slug.");
            }
            else if (!keys.Add(entry.Key))
            {
                errors.Add($"{label}: the key is listed twice.");
            }

            if (string.IsNullOrWhiteSpace(entry.Name) || entry.Name != entry.Name.Trim())
            {
                errors.Add($"{label}: 'name' is required, without leading or trailing spaces.");
            }
            else if (!names.Add(entry.Name))
            {
                errors.Add($"{label}: the name '{entry.Name}' is listed twice.");
            }

            if (entry.Type is null || !Types.TryGetValue(entry.Type, out var type))
            {
                errors.Add($"{label}: 'type' is one of {string.Join(", ", Types.Keys)}.");
                continue;
            }

            var versions = new List<BenchmarkVersion>();
            foreach (var (level, version) in new[] { (BenchmarkLevel.Rx, entry.Versions?.Rx), (BenchmarkLevel.Scaled, entry.Versions?.Scaled), (BenchmarkLevel.Beginner, entry.Versions?.Beginner) })
            {
                var where = $"{label} {Code(level)}";
                if (version is null)
                {
                    errors.Add($"{where}: the version is missing; a benchmark has rx, scaled and beginner.");
                    continue;
                }

                versions.Add(ParseVersion(level, version, type, where, movements, errors));
            }

            benchmarks.Add(new Benchmark(entry.Key ?? "", entry.Name ?? "", type, versions));
        }

        if (benchmarks.Count == 0)
        {
            errors.Add("The file lists no benchmark.");
        }

        return errors.Count > 0 ? throw new InvalidCatalogueException("benchmark", errors) : new BenchmarkCatalogue(benchmarks);
    }

    private static BenchmarkVersion ParseVersion(BenchmarkLevel level, SeedVersion version, PartType type, string where, MovementCatalogue movements, List<string> errors)
    {
        // The bounds of the form and of the table's check constraints (ADR 0006).
        void Check(string field, int? value, bool used, int min, int max)
        {
            if (used && (value is null || value < min || value > max))
            {
                errors.Add($"{where}: '{field}' is required for this type, {min} to {max}.");
            }
            else if (!used && value is not null)
            {
                errors.Add($"{where}: '{field}' does not apply to this type.");
            }
        }

        Check("durationSeconds", version.DurationSeconds, type == PartType.Amrap, 1, 7200);
        Check("timeCapSeconds", version.TimeCapSeconds, type == PartType.ForTime, 1, 7200);
        Check("intervalSeconds", version.IntervalSeconds, type == PartType.Emom, 10, 600);
        Check("intervalCount", version.IntervalCount, type == PartType.Emom, 1, 120);

        if (version.Description is { } description && (string.IsNullOrWhiteSpace(description) || description.Length > SessionPart.DescriptionMaxLength))
        {
            errors.Add($"{where}: a 'description' has 1 to {SessionPart.DescriptionMaxLength} characters.");
        }

        var lines = version.Lines ?? [];
        if (lines.Count is 0 or > PartMovement.MaxPerPart)
        {
            errors.Add($"{where}: a version has 1 to {PartMovement.MaxPerPart} lines.");
        }

        return new BenchmarkVersion(level, version.Description, version.DurationSeconds, version.TimeCapSeconds, version.IntervalSeconds, version.IntervalCount, [.. lines.Select(l => ParseLine(l, where, movements, errors))]);
    }

    private static BenchmarkLine ParseLine(SeedLine line, string where, MovementCatalogue movements, List<string> errors)
    {
        var label = $"{where} '{line.Movement}'";
        var movement = line.Movement is null ? null : movements.Find(Movement.KeyOf(line.Movement));
        if (movement is null || movement.Name != line.Movement || movement.IsRest)
        {
            errors.Add($"{label}: the movement is not in movements.json, or not written as there, or is the rest.");
        }

        List<int?> reps;
        if (line.Reps is { } given)
        {
            reps = [.. given.Select(r => (int?)r)];
            if (line.Sets is not null)
            {
                errors.Add($"{label}: 'sets' is only for a line without reps; 'reps' gives one set per entry.");
            }

            if (given.Any(r => r is < 1 or > PartMovement.MaxReps))
            {
                errors.Add($"{label}: reps are 1 to {PartMovement.MaxReps}.");
            }
        }
        else
        {
            reps = [.. Enumerable.Repeat((int?)null, line.Sets ?? 0)];
        }

        if (reps.Count is 0 or > PartMovement.MaxSets)
        {
            errors.Add($"{label}: a line has 1 to {PartMovement.MaxSets} sets.");
        }

        BenchmarkLoad? load = null;
        if (line.Load is { } l)
        {
            if (movement is not null && movement.DefaultUnit != QuantityUnit.Kg)
            {
                errors.Add($"{label}: the movement takes no load.");
            }

            if (l.Men is not > 0 || l.Women is not > 0 || l.Men > Kilograms.Max || l.Women > Kilograms.Max)
            {
                errors.Add($"{label}: a load has 'men' and 'women', each above 0 and at most {Kilograms.Max} kg.");
            }

            load = new BenchmarkLoad(l.Men ?? 0, l.Women ?? 0);
        }

        var quantities = new List<(QuantityUnit, decimal)>();
        foreach (var quantity in line.Quantities ?? [])
        {
            var unit = Quantity.FromCode(quantity.Unit);
            if (unit is null or QuantityUnit.Kg)
            {
                errors.Add($"{label}: '{quantity.Unit}' is not a unit of a quantity; a load is given in 'load'.");
            }
            else if (movement is { IsLift: true })
            {
                errors.Add($"{label}: a lift takes a load only.");
            }
            else if (quantity.Value is not > 0 || quantity.Value > Quantity.Max(unit.Value) || decimal.Round(quantity.Value.Value, 2) != quantity.Value)
            {
                errors.Add($"{label}: a {quantity.Unit} quantity is above 0, at most {Quantity.Max(unit.Value)}, with up to 2 decimals.");
            }
            else if (quantities.Any(q => q.Item1 == unit))
            {
                errors.Add($"{label}: the unit {quantity.Unit} is given twice.");
            }
            else
            {
                quantities.Add((unit.Value, quantity.Value.Value));
            }
        }

        if (line.Reps is null && quantities.Count == 0)
        {
            errors.Add($"{label}: a line without reps has a quantity, such as a distance.");
        }

        return new BenchmarkLine(movement?.Name ?? line.Movement ?? "", reps, load, quantities);
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

    private sealed record SeedFile(List<SeedBenchmark>? Benchmarks);

    private sealed record SeedBenchmark(string? Key, string? Name, string? Type, SeedVersions? Versions);

    private sealed record SeedVersions(SeedVersion? Rx, SeedVersion? Scaled, SeedVersion? Beginner);

    private sealed record SeedVersion(string? Description, int? DurationSeconds, int? TimeCapSeconds, int? IntervalSeconds, int? IntervalCount, List<SeedLine>? Lines);

    private sealed record SeedLine(string? Movement, List<int>? Reps, int? Sets, SeedLoad? Load, List<SeedQuantity>? Quantities);

    private sealed record SeedLoad(decimal? Men, decimal? Women);

    private sealed record SeedQuantity(string? Unit, decimal? Value);
}
