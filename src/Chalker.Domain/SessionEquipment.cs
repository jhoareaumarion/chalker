namespace Chalker.Domain;

/// <summary>
/// A piece of equipment a session needs (#295): an implement of the movement catalogue. A weighted one has its weight
/// when the plan gives it, and how many of that weight.
/// </summary>
public sealed record Equipment(string Implement, int Count = 1, decimal? LoadKg = null);

/// <summary>The equipment of a planned Renfo or WOD, derived from its movements and never stored.</summary>
public static class SessionEquipment
{
    /// <summary>
    /// Everything the parts need, warm-up included, each item once, in the order of
    /// <see cref="MovementCatalogue.ImplementNames"/>: a dumbbell or a kettlebell per weight, one barbell with its
    /// heaviest load. A lift is done with the barbell. Empty for a session that is neither a Renfo nor a WOD (ADR 0049).
    /// </summary>
    public static IReadOnlyList<Equipment> For(Session session, MovementCatalogue catalogue)
    {
        if (!session.Parts.Any(p => (p is AccessoryPart && !p.IsWarmup) || SessionRun.IsWod(p)))
        {
            return [];
        }

        return Gathered(session.Parts.SelectMany(part => Needed(part, catalogue)));
    }

    /// <summary>What one part needs (#320), each item once, in the same order.</summary>
    public static IReadOnlyList<Equipment> Of(SessionPart part, MovementCatalogue catalogue) => Gathered(Needed(part, catalogue));

    /// <summary>Whether a step of a run is done with the barbell, and so loaded with plates (#333).</summary>
    public static bool UsesBar(RunStep step, MovementCatalogue catalogue) =>
        step.Force is not null || (step.Line is { } line && Needed(line, catalogue).Any(e => e.Implement == "barbell"));

    private static IEnumerable<Equipment> Needed(SessionPart part, MovementCatalogue catalogue) => part switch
    {
        StrengthPart strength => strength.Sets.Select(s => new Equipment("barbell", LoadKg: s.LoadKg > 0 ? s.LoadKg : null)),
        _ => part.Movements.SelectMany(line => Needed(line, catalogue)),
    };

    private static IReadOnlyList<Equipment> Gathered(IEnumerable<Equipment> needed) =>
        [.. needed
            .GroupBy(e => e.Implement)
            .OrderBy(g => MovementCatalogue.ImplementNames.Index().First(i => i.Item == g.Key).Index)
            .SelectMany(Once)];

    private static IEnumerable<Equipment> Needed(PartMovement line, MovementCatalogue catalogue)
    {
        var movement = line.Movement!;
        // An athlete's own movement has no implements, even under a seeded name, until the seed completes it.
        var implements = (movement.IsSeeded ? catalogue.Find(movement.NameKey)?.Implements : null) ?? [];
        var load = line.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg);
        foreach (var implement in movement.IsLift ? implements.Append("barbell").Distinct() : implements)
        {
            yield return implement switch
            {
                "dumbbell" or "kettlebell" => new Equipment(implement, load is { Pair: true } ? 2 : 1, load?.Value),
                "barbell" => new Equipment(implement, LoadKg: load?.Value),
                _ => new Equipment(implement),
            };
        }
    }

    private static IEnumerable<Equipment> Once(IGrouping<string, Equipment> items)
    {
        var weighted = items.Where(e => e.LoadKg is not null).ToList();
        if (weighted.Count == 0)
        {
            return [items.MaxBy(e => e.Count)!];
        }

        // Plates are added to one bar; bells of different weights are different items.
        return items.Key == "barbell"
            ? [weighted.MaxBy(e => e.LoadKg)!]
            : weighted.GroupBy(e => e.LoadKg).OrderBy(g => g.Key).Select(g => g.MaxBy(e => e.Count)!);
    }
}
