namespace Chalker.Domain;

/// <summary>
/// The load to propose for a movement from what the athlete really lifted (#323): the heaviest load of the last plan
/// in which they did it, a step up when every planned set reached the top of the target, a step down when a set fell
/// short of it. Only the working sets of Renfo parts count: a Force part aims at other reps.
/// </summary>
public static class LoadProgression
{
    /// <summary>The step of a barbell, 2.5 kg on each side.</summary>
    private const decimal BarbellStepKg = 5m;

    /// <summary>The step of a movement with neither a barbell nor a bell.</summary>
    private const decimal OtherStepKg = 2.5m;

    private const decimal EmptyBarKg = 20m;

    /// <param name="sessions">The athlete's done sessions that were plans, the most recent first, with their parts and planned sets.</param>
    /// <param name="movementId">The movement to load.</param>
    /// <param name="bell">The list its load is taken from, for a dumbbell or kettlebell movement.</param>
    /// <param name="barbell">Done with a barbell.</param>
    /// <returns>Null when no session tells anything of this movement.</returns>
    public static (decimal LoadKg, bool Pair)? Next(IEnumerable<Session> sessions, Guid movementId, StandardKind? bell, bool barbell)
    {
        foreach (var session in sessions)
        {
            var planned = session.PlannedSets.Count(p => p.MovementId == movementId && !p.IsWarmup && p.Reps is not null);
            if (planned == 0)
            {
                continue;
            }

            var done = SessionRun.Steps(session)
                .Where(s => s.MovementId == movementId && s.Part is AccessoryPart && !s.Part.IsWarmup && s.Line?.IsWarmup != true)
                .ToList();
            if (done.Where(s => s.LoadKg > 0).MaxBy(s => s.LoadKg) is not { LoadKg: { } heaviest } top)
            {
                continue;
            }

            var move = done.Any(s => s.Reps < Prescription.Base.MinReps) ? -1
                : done.Count >= planned && done.All(s => s.Reps >= Prescription.Base.MaxReps) ? 1
                : 0;
            return (Step(heaviest, move, bell, barbell), top.Pair);
        }

        return null;
    }

    private static decimal Step(decimal load, int move, StandardKind? bell, bool barbell)
    {
        if (move == 0)
        {
            return load;
        }

        if (bell is { } kind)
        {
            // The next standard one; the load itself when there is none that way.
            var bells = Standards.Values(kind).Where(kg => move > 0 ? kg > load : kg < load).ToList();
            return bells.Count == 0 ? load : move > 0 ? bells.Min() : bells.Max();
        }

        var next = load + (move * (barbell ? BarbellStepKg : OtherStepKg));
        // Never under the empty bar, unless they already were.
        var floor = barbell ? Math.Min(load, EmptyBarKg) : OtherStepKg;
        return Math.Clamp(next, floor, Kilograms.Max);
    }
}
