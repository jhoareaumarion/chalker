namespace Chalker.Domain;

/// <summary>
/// The rests a run plays between the sets of a Force part the app proposed (#711). A plan stores its sets only (ADR 0045):
/// the rests its page showed are worked out again, from what the part is.
/// </summary>
public static class ForceRests
{
    /// <summary>The seconds after each set but the last, or null for an ordinary Force part, which has no rest.</summary>
    /// <param name="part">The part, with its sets.</param>
    /// <param name="seed">The lift of the part in the catalogue.</param>
    /// <param name="proposed">Whether the session is a Renfo proposed for this lift (ADR 0046).</param>
    public static IReadOnlyList<int>? Of(StrengthPart part, SeedMovement seed, bool proposed)
    {
        var sets = part.Sets.OrderBy(s => s.Position).ToList();
        if (part.Times > 1 || sets.Count < 2 || part.LiftIds().Count != 1)
        {
            return null;
        }

        if (proposed)
        {
            var rest = (seed.Drop ? Prescription.DropLift : Prescription.Lift).RestSeconds;
            return [.. sets.SkipLast(1).Select(s => s.IsWarmup ? RenfoPlanner.LiftWarmupRestSeconds : rest)];
        }

        if (part.FirstPrSearch || IsFirstSingle(sets, seed))
        {
            return [.. sets.Skip(1).Select(_ => PrAttempts.OpenRestSeconds)];
        }

        if (!PrAttempts.IsAttempt(part))
        {
            return null;
        }

        var attempt = PrAttempts.AttemptRest(seed, sets[^1].Reps);
        // The ramp of an estimate starts with 3 reps, that of a record with 5; a dropped lift rests as long in both.
        if (sets[0].Reps == PrAttempts.EstimateFirstReps)
        {
            attempt = PrAttempts.OpenRestSeconds;
        }

        return [.. sets.Skip(1).Select(next => next.IsWarmup ? PrAttempts.WarmupRestSeconds : attempt)];
    }

    // The first PR of a dropped lift is planned as the empty bar, then one single; it is not a guided search.
    private static bool IsFirstSingle(List<StrengthSet> sets, SeedMovement seed) =>
        seed.Drop && sets is [{ IsWarmup: true, LoadKg: LiftEstimates.Bar }, { IsWarmup: false, Reps: 1 }];
}
