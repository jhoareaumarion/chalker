namespace Chalker.Domain;

/// <summary>
/// The load to propose for a movement from what the athlete really lifted (#323): the heaviest load of the last plan
/// in which they did it, a step up when every planned set reached the top of the target, a step down when a set fell
/// short of its bottom. The target is that of the prescription the movement was planned with (#357, ADR 0035), found
/// again from the reps planned. Only the working sets of Renfo parts count: a Force part aims at other reps.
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
    /// <param name="proposed">The prescription the movement is now proposed with.</param>
    /// <returns>
    /// Null when no session tells anything of this movement, or when the last one that does planned it with another
    /// prescription: the load then starts again from the 1RM.
    /// </returns>
    public static (decimal LoadKg, bool Pair)? Next(IEnumerable<Session> sessions, Guid movementId, StandardKind? bell, bool barbell, Prescription proposed)
    {
        foreach (var session in sessions)
        {
            var reps = session.PlannedSets.Where(p => p.MovementId == movementId && !p.IsWarmup && p.Reps is not null).Select(p => (int)p.Reps!.Value).ToList();
            var planned = reps.Count;
            // A loaded hold has no reps: its sets are timed (#358). One planned without its load tells the load chosen in the run (#714).
            var held = session.PlannedSets.Where(p => p.MovementId == movementId && !p.IsWarmup && p.Reps is null && p.Seconds is not null).ToList();
            if (planned == 0 && held.Count == 0)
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

            if (planned == 0)
            {
                return (Step(heaviest, HeldMove(held), bell, barbell), top.Pair);
            }

            var was = PlannedWith(reps, proposed);
            if (was != proposed)
            {
                return null;
            }

            // A power load stays at its share of the 1RM, so that the bar stays fast: it never steps.
            var move = was == Prescription.Power ? 0
                : done.Any(s => s.Reps < was.MinReps) ? -1
                : done.Count >= planned && done.All(s => s.Reps >= was.MaxReps) ? 1
                : 0;
            return (Step(heaviest, move, bell, barbell), top.Pair);
        }

        return null;
    }

    /// <summary>
    /// A step up when every planned set of a hold was held for <see cref="RenfoPlanner.MaxHoldSeconds"/>, a step down
    /// when one was held for less than <see cref="RenfoPlanner.HoldSeconds"/>; none when the run did not time them.
    /// </summary>
    private static int HeldMove(List<PlannedSet> sets) =>
        sets.Any(s => s.HeldSeconds < RenfoPlanner.HoldSeconds) ? -1
        : sets.All(s => s.HeldSeconds >= RenfoPlanner.MaxHoldSeconds) ? 1
        : 0;

    /// <summary>
    /// The prescription a movement was planned with, which no column stores: power for a power movement, which is
    /// always proposed so; else strength when its working sets were planned with <see cref="Prescription.Strength"/>'s
    /// top of 6 reps or fewer; else base. The targets do not overlap, and a plan of before the types, at 12 reps, reads
    /// as base.
    /// </summary>
    private static Prescription PlannedWith(List<int> reps, Prescription proposed) =>
        proposed == Prescription.Power ? Prescription.Power
        : reps.Max() <= Prescription.Strength.MaxReps ? Prescription.Strength
        : Prescription.Base;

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
