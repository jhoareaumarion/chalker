namespace Chalker.Domain;

/// <summary>
/// The muscles a session worked (#61, ADR 0014), derived on each view and never stored. Each part counts once, its
/// weight shared between its movements: a movement adds its level (3 principal, 2 secondary, 1 support) divided by
/// the number of movements in its part. Levels are relative to the session's highest score: principal above two
/// thirds of it, secondary above one third, support otherwise.
/// </summary>
public static class SessionMuscles
{
    /// <summary>
    /// A common multiple of every possible part size (1 to 15 movements), so that each share is a whole number and
    /// the thirds compare exactly.
    /// </summary>
    private const long Scale = 360360;

    /// <param name="parts">
    /// For each part that counts, the levels of each of its movements; null for a movement without levels (one an
    /// athlete added), which adds nothing but takes its share. A part without movements counts nothing.
    /// </param>
    /// <returns>The session's levels, each in the map's muscle order; null when no movement has levels.</returns>
    public static MuscleLevels? Combine(IEnumerable<IReadOnlyList<MuscleLevels?>> parts)
    {
        var scores = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var part in parts.Where(p => p.Count > 0))
        {
            var share = Scale / part.Count;
            foreach (var levels in part.OfType<MuscleLevels>())
            {
                foreach (var (muscles, level) in new[] { (levels.Principal, 3), (levels.Secondary, 2), (levels.Support, 1) })
                {
                    foreach (var muscle in muscles)
                    {
                        scores[muscle] = scores.GetValueOrDefault(muscle) + (level * share);
                    }
                }
            }
        }

        if (scores.Count == 0)
        {
            return null;
        }

        var top = scores.Values.Max();
        var ordered = MovementCatalogue.Muscles.Where(scores.ContainsKey).ToList();
        return new MuscleLevels(
            [.. ordered.Where(m => 3 * scores[m] > 2 * top)],
            [.. ordered.Where(m => 3 * scores[m] <= 2 * top && 3 * scores[m] > top)],
            [.. ordered.Where(m => 3 * scores[m] <= top)]);
    }
}
