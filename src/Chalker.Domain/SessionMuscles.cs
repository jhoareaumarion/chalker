namespace Chalker.Domain;

/// <summary>
/// The muscles a session worked (#61, ADR 0020), derived on each view and never stored. A muscle's score is the sum,
/// over the sets that count, of its muscle factor (principal 1, secondary 0.5, support 0) times the set's effort
/// factor. The levels come from fixed thresholds, so a light session looks lighter than a heavy one. Free-form parts and
/// the warm-up work of Strength and Renfo parts count nothing (<see cref="SessionPart.CanBeWarmup"/>).
/// </summary>
public static class SessionMuscles
{
    /// <summary>The scores from which a muscle of one session is principal, secondary and support.</summary>
    public static readonly MuscleThresholds Thresholds = new(Principal: 5, Secondary: 3, Support: 1);

    /// <summary>An AMRAP, For Time or EMOM counts one set per this many seconds, shared between its movements.</summary>
    private const decimal SecondsPerSet = 120;

    /// <inheritdoc cref="Scores" path="/param"/>
    /// <returns>The levels, each in the map's muscle order; null when no muscle reaches a level.</returns>
    public static MuscleLevels? Of(
        IEnumerable<SessionPart> parts,
        Func<Guid, MuscleLevels?> levels,
        Func<Guid, bool> isRest,
        Func<Guid, int?, decimal?, decimal> effort,
        bool skipWarmups = true) =>
        Levels(Scores(parts, levels, isRest, effort, skipWarmups), Thresholds);

    /// <summary>The levels of muscle scores; null when no muscle reaches the lowest threshold.</summary>
    public static MuscleLevels? Levels(IReadOnlyDictionary<string, decimal> scores, MuscleThresholds thresholds)
    {
        // Shares such as thirds are not exact in decimal: round before comparing with the thresholds.
        var rounded = scores.ToDictionary(s => s.Key, s => Math.Round(s.Value, 6), StringComparer.Ordinal);
        List<string> Between(decimal from, decimal below) =>
            [.. MovementCatalogue.Muscles.Where(m => rounded.GetValueOrDefault(m) >= from && rounded.GetValueOrDefault(m) < below)];

        var result = new MuscleLevels(
            Between(thresholds.Principal, decimal.MaxValue),
            Between(thresholds.Secondary, thresholds.Principal),
            Between(thresholds.Support, thresholds.Secondary));
        return result.Principal.Count + result.Secondary.Count + result.Support.Count > 0 ? result : null;
    }

    /// <summary>The score of each muscle a session worked; a muscle it did not work is missing.</summary>
    /// <param name="parts">The session's parts, with their sets and movement lines.</param>
    /// <param name="levels">A movement's levels; null for one without (added by an athlete), which adds nothing.</param>
    /// <param name="isRest">Whether a movement is the rest entry (#95), which takes no share.</param>
    /// <param name="effort">The effort factor of a set, from its movement, reps and load (<see cref="SetEffort.Factor"/>).</param>
    public static IReadOnlyDictionary<string, decimal> Scores(
        IEnumerable<SessionPart> parts,
        Func<Guid, MuscleLevels?> levels,
        Func<Guid, bool> isRest,
        Func<Guid, int?, decimal?, decimal> effort,
        bool skipWarmups = true)
    {
        var scores = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var (movementId, sets) in Sets(parts, isRest, effort, skipWarmups))
        {
            foreach (var (muscle, score) in Of(levels(movementId), sets))
            {
                scores[muscle] = scores.GetValueOrDefault(muscle) + score;
            }
        }

        return scores;
    }

    /// <summary>
    /// What each movement of a session gave to the muscles it worked, for the muscle review (#400): the same sets as
    /// <see cref="Scores"/>, so the movements add up to the session's scores. A movement worked no muscle is left out.
    /// </summary>
    public static IReadOnlyList<MovementWork> Work(
        IEnumerable<SessionPart> parts,
        Func<Guid, MuscleLevels?> levels,
        Func<Guid, bool> isRest,
        Func<Guid, int?, decimal?, decimal> effort,
        bool skipWarmups = true)
    {
        var work = new Dictionary<Guid, Dictionary<string, decimal>>();
        foreach (var (movementId, sets) in Sets(parts, isRest, effort, skipWarmups))
        {
            foreach (var (muscle, score) in Of(levels(movementId), sets))
            {
                var scores = work.TryGetValue(movementId, out var found) ? found : work[movementId] = new Dictionary<string, decimal>(StringComparer.Ordinal);
                scores[muscle] = scores.GetValueOrDefault(muscle) + score;
            }
        }

        return [.. work.Select(w => new MovementWork(w.Key, w.Value))];
    }

    /// <summary>The score a number of sets of a movement gives each muscle: its muscle factor times the sets. Support gives nothing.</summary>
    private static IEnumerable<KeyValuePair<string, decimal>> Of(MuscleLevels? muscles, decimal sets)
    {
        if (muscles is null)
        {
            yield break;
        }

        foreach (var (ids, factor) in new[] { (muscles.Principal, 1m), (muscles.Secondary, 0.5m) })
        {
            foreach (var muscle in ids)
            {
                yield return new(muscle, factor * sets);
            }
        }
    }

    /// <summary>The sets that count, as the effort-weighted number of sets of each movement, in the order of the parts.</summary>
    private static IEnumerable<(Guid MovementId, decimal Sets)> Sets(
        IEnumerable<SessionPart> parts,
        Func<Guid, bool> isRest,
        Func<Guid, int?, decimal?, decimal> effort,
        bool skipWarmups)
    {
        decimal Effort(PartMovement set) => effort(
            set.MovementId,
            set.Reps,
            set.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg && !q.Pair)?.Value);

        foreach (var part in parts)
        {
            var skips = skipWarmups && part.CanBeWarmup;
            if (skips && part.IsWarmup)
            {
                continue;
            }

            var lines = part.Movements.Where(m => (!skips || !m.IsWarmup) && !isRest(m.MovementId)).ToList();
            switch (part)
            {
                case StrengthPart strength:
                    foreach (var set in strength.Sets.Where(s => !skips || !s.IsWarmup))
                    {
                        yield return (set.MovementId, effort(set.MovementId, set.Reps, set.LoadKg) * part.Times);
                    }

                    break;
                case AccessoryPart:
                    foreach (var set in lines)
                    {
                        yield return (set.MovementId, Effort(set) * part.RoundsOf(set));
                    }

                    break;
                default:
                    // A movement counts once in its part even on several lines (ADR 0015).
                    var movements = lines.GroupBy(m => m.MovementId).ToList();
                    foreach (var movement in movements)
                    {
                        yield return (movement.Key, Seconds(part) * part.Times / SecondsPerSet / movements.Count * movement.Average(Effort));
                    }

                    break;
            }
        }
    }

    private static int Seconds(SessionPart part) => part switch
    {
        AmrapPart amrap => amrap.DurationSeconds,
        ForTimePart forTime => forTime.TimeSeconds ?? forTime.TimeCapSeconds ?? 0,
        EmomPart emom => emom.TotalSeconds,
        _ => 0,
    };
}

/// <summary>The lowest score of each level of a muscle map.</summary>
public sealed record MuscleThresholds(decimal Principal, decimal Secondary, decimal Support);

/// <summary>What one movement of a session gave to each muscle it worked (#400).</summary>
public sealed record MovementWork(Guid MovementId, IReadOnlyDictionary<string, decimal> Scores);
