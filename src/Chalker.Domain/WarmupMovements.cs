namespace Chalker.Domain;

/// <summary>
/// The movements that warm up given muscles (#220), from the list the owner approved. How long the warm-up lasts and
/// where it goes in the session belong to whoever proposes it (#204).
/// </summary>
public static class WarmupMovements
{
    /// <summary>Movements that get the whole body going: one opens every warm-up.</summary>
    public static readonly IReadOnlyList<string> General = ["Run", "Row erg", "Ski erg", "Echo bike", "Inchworm"];

    /// <summary>Light movements, chosen for the muscles they work.</summary>
    public static readonly IReadOnlyList<string> Targeted =
    [
        "Ring row", "Dead hang", "Scap pull-up", "Band pull-apart",
        "Push-up", "Knee push-up", "Scap push-up", "PVC pass-through",
        "Plank", "Hollow hold", "Arch hold", "Dead bug",
        "Air squat", "Walking lunge", "Glute bridge", "Cossack squat",
        "Wrist circles",
    ];

    /// <summary>
    /// One general movement, then as few targeted ones as a greedy choice finds to work every muscle of
    /// <paramref name="muscles"/>. A movement works its principal muscles; a muscle that is principal in no targeted
    /// movement (hamstrings, calves) also counts where it is secondary. The general movement is the one that works the
    /// most of what no targeted movement reaches, then the most muscles; ties keep the order of the lists.
    /// </summary>
    /// <param name="muscles">The muscles to prepare, such as the principal ones of a Renfo's movements.</param>
    /// <param name="catalogue">The seeded movements, which hold every name of both lists.</param>
    /// <returns>Names of the catalogue, in the order to do them.</returns>
    /// <param name="area">Where the warm-up is done (ADR 0034): only movements that can be done there are chosen.</param>
    public static IReadOnlyList<string> For(IEnumerable<string> muscles, MovementCatalogue catalogue, TrainingArea? area = null)
    {
        MuscleLevels Levels(string name) => catalogue.Find(Movement.KeyOf(name))!.Muscles;
        IReadOnlyList<string> Here(IReadOnlyList<string> names) => area is null ? names : [.. names.Where(n => area.Allows(catalogue.Find(Movement.KeyOf(n))!))];
        var (General, Targeted) = (Here(WarmupMovements.General), Here(WarmupMovements.Targeted));

        var left = muscles.ToHashSet(StringComparer.Ordinal);
        var neverPrincipal = left.Except(Targeted.SelectMany(n => Levels(n).Principal)).ToHashSet(StringComparer.Ordinal);
        IEnumerable<string> Works(string name) => Levels(name).Principal.Concat(Levels(name).Secondary.Where(neverPrincipal.Contains));

        var unreached = neverPrincipal.Except(Targeted.SelectMany(Works)).ToList();
        List<string> chosen = [General.MaxBy(n => (Works(n).Count(unreached.Contains), Works(n).Count(left.Contains)))!];
        while (Targeted.MaxBy(n => Works(n).Count(left.Contains)) is { } best && Works(best).Any(left.Contains))
        {
            chosen.Add(best);
            left.ExceptWith(Works(best));
        }

        return chosen;
    }
}
