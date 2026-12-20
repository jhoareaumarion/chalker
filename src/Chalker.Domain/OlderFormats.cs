using System.Globalization;

namespace Chalker.Domain;

/// <summary>
/// The older formats of a part that have an equivalent today, brought to it at each save (#791, ADR 0054), so that the long
/// form, a photo, a session done again and an entry queued on a phone do not bring them back. The migration
/// <c>RoundsAndRests</c> did the same to the saved sessions: a rule changed here no longer matches what it wrote.
/// </summary>
internal static class OlderFormats
{
    /// <summary>The parts as typed, in the formats of today; each keeps its place, so that an error still names its part.</summary>
    public static IReadOnlyList<PartFields> Converted(IReadOnlyList<PartFields> parts, BenchmarkCatalogue? benchmarks)
    {
        // A session is not made of rests: one that would be is left as it is.
        var trains = parts.Any(p => p.Type != PartType.Rest && !IsOnlyRest(p));
        return [.. parts.Select(p => p switch
        {
            { Type: PartType.ForTime } => InRounds(p, benchmarks),
            { Type: PartType.Accessory } when trains && IsOnlyRest(p) => new PartFields(PartType.Rest, null, SourceText: p.SourceText, Rest: p.Movements![0].Reps),
            { Type: PartType.Accessory } => RestsPerSet(p),
            _ => p,
        })];
    }

    /// <summary>A For Time done N times is one block of N rounds; an attempt of a benchmark keeps its count, which is a difference from what it prescribes.</summary>
    private static PartFields InRounds(PartFields part, BenchmarkCatalogue? benchmarks) =>
        part.BlockRounds is not { Count: > 0 }
        && Count(part) is > 1 and var times
        && !(benchmarks?.Find(part.BenchmarkKey)?.Type == PartType.ForTime && BenchmarkCatalogue.LevelFromCode(part.BenchmarkVersion) is not null)
            ? part with { Times = null, BlockRounds = [times.ToString(CultureInfo.InvariantCulture)], Movements = [.. (part.Movements ?? []).Select(l => l with { Block = 0 })] }
            : part;

    /// <summary>In a Renfo done once, a rest said once was taken after each set: it is said for as many sets as the movement with the most.</summary>
    private static PartFields RestsPerSet(PartFields part)
    {
        var lines = part.Movements ?? [];
        var most = IsDoneOnce(part) ? lines.Where(l => !l.IsRest).Select(Sets).DefaultIfEmpty(0).Max() : 0;
        return most is > 1 and <= PartMovement.MaxSets && lines.Any(IsSaidOnce)
            ? part with { Movements = [.. lines.Select(l => IsSaidOnce(l) ? l with { MoreSets = [.. Enumerable.Repeat(new LineSetFields(l.Reps), most - 1)] } : l)] }
            : part;
    }

    /// <summary>A Renfo that holds one rest, and no word that a rest between two parts would lose.</summary>
    private static bool IsOnlyRest(PartFields part) =>
        part is { Type: PartType.Accessory, Warmup: false, Movements: [var only] } && string.IsNullOrWhiteSpace(part.Description) && IsDoneOnce(part) && IsSaidOnce(only);

    private static bool IsSaidOnce(LineFields line) => line.IsRest && Sets(line) == 1 && SessionInput.RestDuration(line.Reps) is > 0;

    private static int Sets(LineFields line) => 1 + (line.MoreSets?.Count ?? 0);

    // The steps post the rounds of a Renfo of one block as those of a block.
    private static bool IsDoneOnce(PartFields part) => part.BlockRounds switch
    {
        null or [] => Count(part) == 1,
        [var only] => only?.Trim() == "1",
        _ => false,
    };

    /// <summary>The times a part is done, 1 when blank; null when they are refused.</summary>
    private static int? Count(PartFields part) => part.Times?.Trim() switch
    {
        null or "" => 1,
        var text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var times) && times is >= 1 and <= SessionPart.MaxTimes ? times : null,
    };
}
