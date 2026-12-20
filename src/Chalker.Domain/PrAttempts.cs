namespace Chalker.Domain;

/// <summary>What a set of a PR attempt is for.</summary>
public enum PrSetKind
{
    /// <summary>A warm-up set, flagged <c>is_warmup</c> when the feature is on.</summary>
    Warmup,

    /// <summary>A work set below the target.</summary>
    Attempt,

    /// <summary>The set that would be the PR.</summary>
    Target,

    /// <summary>A set to do only while the bar moves easily, after the target of an estimate.</summary>
    Extra,

    /// <summary>A set of the first-PR search drawn as an example: the run decides the real ones (#571).</summary>
    Example,
}

/// <summary>One set of a PR attempt; <see cref="RestSeconds"/> is the rest before the next set, 0 after the last.</summary>
public sealed record PrSet(int Reps, decimal LoadKg, PrSetKind Kind, int RestSeconds);

/// <summary>Where the sets of an attempt come from.</summary>
public enum PrBasis
{
    /// <summary>The athlete's PR at the rep count: a fixed target.</summary>
    Record,

    /// <summary>An estimate: an open ramp with no fixed target.</summary>
    Estimate,

    /// <summary>Nothing to go on: the search for a first record.</summary>
    FirstPr,

    /// <summary>The starting base of a Renfo for a lift without a record or an estimate (#681): never a PR, and not of the PR session.</summary>
    Start,
}

/// <summary>
/// The suggestion for one lift (#547, ADR 0045): <see cref="Sets"/> in order, including the examples of a first-PR search.
/// <see cref="ReferenceKg"/> is the PR or the estimate, <see cref="TargetKg"/> the load that would be a PR (null for a first
/// PR, and once no set changed by the athlete reaches it), <see cref="Max"/> the 1RM the effort of the sets is told against (null for a first PR).
/// </summary>
public sealed record PrAttempt(PrBasis Basis, int Reps, bool Drop, IReadOnlyList<PrSet> Sets, decimal? ReferenceKg, decimal? TargetKg, RepMaxRecord? Pr, LiftEstimate? Estimate, OneRepMax? Max)
{
    /// <summary>The sets the plan holds: all but the examples.</summary>
    public IEnumerable<PrSet> PlanSets => Sets.Where(s => s.Kind != PrSetKind.Example);

    /// <summary>The gain of the target over the PR; null without a PR.</summary>
    public decimal? Gain => Basis == PrBasis.Record ? TargetKg - ReferenceKg : null;
}

/// <summary>
/// The sets of one lift for a PR attempt, from the athlete's records on the plan's date. Never stored (ADR 0045,
/// <c>pr-attempts.md</c>). Loads are rounded to 2.5 kg, never under the bar.
/// </summary>
public static class PrAttempts
{
    private const decimal Step = 2.5m;

    /// <summary>The rest before a warm-up set, in seconds.</summary>
    public const int WarmupRestSeconds = 90;

    /// <summary>The rest before any other set of an estimate's open ramp or of a first PR, in seconds.</summary>
    public const int OpenRestSeconds = 120;

    /// <summary>The reps of the first warm-up set of an estimate's ramp, which tell it from a record's.</summary>
    public const int EstimateFirstReps = 3;

    /// <summary>The rest before the same load is tried again after a failed attempt (<c>pr-attempts.md</c>), in seconds.</summary>
    public const int RetryRestSeconds = 180;

    /// <summary>
    /// Whether a Force part is a PR attempt (#570): nothing is stored to say it, so it is told by its shape, the one the PR
    /// session page writes. One lift; warm-up sets, then at least two work sets of the same 1, 3 or 5 reps with rising loads;
    /// two sets in a row can have the same load, as the rounded ones of a light estimate do, but not all of them.
    /// A part of another shape, or planned without the warm-up flag, is an ordinary one: « Échec » only marks its set.
    /// </summary>
    public static bool IsAttempt(StrengthPart part)
    {
        var sets = part.Sets.OrderBy(s => s.Position).ToList();
        var work = sets.Where(s => !s.IsWarmup).ToList();
        var warmups = sets.Count - work.Count;
        return part.LiftIds().Count == 1
            && warmups > 0
            && sets.Take(warmups).All(s => s.IsWarmup)
            && work.Count >= 2
            && RepMaxRecord.RepChoices.Contains(work[0].Reps)
            && work.All(s => s.Reps == work[0].Reps)
            && work[0].LoadKg < work[^1].LoadKg
            && work.Zip(work.Skip(1)).All(pair => pair.First.LoadKg <= pair.Second.LoadKg);
    }

    public static PrAttempt For(Movement lift, SeedMovement seed, int reps, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, MovementCatalogue catalogue, DateOnly asOf)
    {
        if (PrRules.CurrentPr(records.Where(r => r.MovementId == lift.Id && r.Reps == reps && r.PerformedOn <= asOf)) is { } pr)
        {
            return OfRecord(pr, seed, reps);
        }

        return LiftEstimates.Of(lift, reps, lifts, records, catalogue, asOf) is { } estimate
            ? OfEstimate(lift, estimate, seed, reps, asOf)
            : FirstPr(seed, reps);
    }

    /// <summary>The load to beat a PR with: 2.5 % more, rounded to 2.5 kg, at least 2.5 kg more (<c>pr-attempts.md</c>).</summary>
    public static decimal TargetOf(decimal prKg) => Math.Max(LiftEstimates.Round(prKg * 1.025m), prKg + Step);

    /// <summary>
    /// The attempt once the athlete changed its sets (ADR 0056). The reference stays; the target is the heaviest work set at
    /// the reps attempted that beats the PR, or the first that reaches the estimate, the sets after it being extra; there may
    /// be none. The examples of a first-PR search go on from its last set. <paramref name="flagged"/> is false when the
    /// warm-up feature is off: the warm-up sets are then those lighter than the first attempt proposed.
    /// </summary>
    public static PrAttempt With(PrAttempt proposed, SeedMovement seed, IReadOnlyList<(int Reps, decimal LoadKg, bool Warmup)> sets, bool flagged)
    {
        var first = proposed.Sets.First(s => s.Kind != PrSetKind.Warmup).LoadKg;
        var changed = sets.Select(s => (s.Reps, s.LoadKg, Kind: (flagged ? s.Warmup : s.LoadKg < first) ? PrSetKind.Warmup : PrSetKind.Attempt)).ToList();
        if (proposed.Basis == PrBasis.FirstPr)
        {
            var load = changed[^1].LoadKg;
            foreach (var step in SearchSteps(seed).Skip(1))
            {
                load += step;
                changed.Add((proposed.Reps, load, PrSetKind.Example));
            }

            return proposed with { Sets = WithRests(changed, OpenRestSeconds, warmupRest: OpenRestSeconds) };
        }

        var reached = changed.Where(s => s.Kind == PrSetKind.Attempt && s.Reps == proposed.Reps
            && (proposed.Basis == PrBasis.Record ? s.LoadKg > proposed.ReferenceKg : s.LoadKg >= proposed.ReferenceKg)).ToList();
        decimal? target = reached.Count == 0 ? null : proposed.Basis == PrBasis.Record ? reached.Max(s => s.LoadKg) : reached[0].LoadKg;
        if (target is not null)
        {
            var at = changed.FindIndex(s => s.Kind == PrSetKind.Attempt && s.Reps == proposed.Reps && s.LoadKg == target);
            for (var i = at; i < changed.Count; i++)
            {
                if (i == at || (proposed.Basis == PrBasis.Estimate && changed[i].Kind == PrSetKind.Attempt))
                {
                    changed[i] = changed[i] with { Kind = i == at ? PrSetKind.Target : PrSetKind.Extra };
                }
            }
        }

        return proposed with { Sets = WithRests(changed, proposed.Basis == PrBasis.Record ? AttemptRest(seed, proposed.Reps) : OpenRestSeconds), TargetKg = target };
    }

    private static PrAttempt OfRecord(RepMaxRecord pr, SeedMovement seed, int reps)
    {
        var r = pr.LoadKg;
        var target = TargetOf(r);
        var rest = AttemptRest(seed, reps);
        (int Reps, decimal Pct)[] warmups;
        decimal[] attempts;
        if (seed.Drop)
        {
            warmups = [(3, 0.50m), (2, 0.70m), (1, 0.80m), (1, 0.88m)];
            attempts = [0.94m, 0.97m, 1m];
        }
        else if (reps == 1)
        {
            warmups = [(5, 0.50m), (3, 0.70m), (1, 0.85m)];
            attempts = [0.92m, 0.97m, 1m];
        }
        else
        {
            warmups = [(5, 0.50m), (3, 0.70m), (2, 0.85m)];
            attempts = [0.95m, 1m];
        }

        var sets = new List<(int Reps, decimal LoadKg, PrSetKind Kind)>();
        sets.AddRange(warmups.Select(w => (w.Reps, LiftEstimates.Round(r * w.Pct), PrSetKind.Warmup)));
        sets.AddRange(attempts.Select((p, i) => (reps, p == 1m ? target : LiftEstimates.Round(target * p), i == attempts.Length - 1 ? PrSetKind.Target : PrSetKind.Attempt)));
        var source = reps == 1 ? OneRepMaxSource.Recorded : reps == 3 ? OneRepMaxSource.FromThreeRepMax : OneRepMaxSource.FromFiveRepMax;
        return new PrAttempt(PrBasis.Record, reps, seed.Drop, WithRests(sets, rest), r, target, pr, null, new OneRepMax(OneRepKg(r, reps), source, pr, Converted: false));
    }

    private static PrAttempt OfEstimate(Movement lift, LiftEstimate estimate, SeedMovement seed, int reps, DateOnly asOf)
    {
        var e = estimate.LoadKg;
        var sets = new List<(int Reps, decimal LoadKg, PrSetKind Kind)>
        {
            (EstimateFirstReps, LiftEstimates.Round(e * 0.50m), PrSetKind.Warmup),
            (2, LiftEstimates.Round(e * 0.70m), PrSetKind.Warmup),
            (1, LiftEstimates.Round(e * 0.80m), PrSetKind.Warmup),
            (reps, LiftEstimates.Round(e * 0.88m), PrSetKind.Attempt),
            (reps, LiftEstimates.Round(e * 0.94m), PrSetKind.Attempt),
            (reps, e, PrSetKind.Target),
            (reps, LiftEstimates.Round(e * 1.025m), PrSetKind.Extra),
            (reps, LiftEstimates.Round(e * 1.05m), PrSetKind.Extra),
        };

        // The estimate has no record behind it: a stand-in carries its 1RM, which only its load is read from.
        var stand = RepMaxRecord.Create(lift.Id, new RepMaxInput.Valid(reps, e, asOf, null), DateTimeOffset.UnixEpoch);
        return new PrAttempt(PrBasis.Estimate, reps, seed.Drop, WithRests(sets, OpenRestSeconds), e, e, null, estimate,
            new OneRepMax(OneRepKg(e, reps), OneRepMaxSource.Recorded, stand, Converted: true));
    }

    /// <summary>
    /// The first-PR search (<c>lift-links.md</c>): a strength lift from the empty bar for 10 reps, then sets of 3 with a step
    /// that depends on the body half; a lift that is dropped from the empty bar for 3, then singles. The plan holds the first
    /// set of the search; the next loads come from the reps in reserve, in the run (#571), so the rest is an example.
    /// </summary>
    private static PrAttempt FirstPr(SeedMovement seed, int reps)
    {
        var bar = LiftEstimates.Bar;
        var sets = new List<(int Reps, decimal LoadKg, PrSetKind Kind)>();
        if (seed.Drop)
        {
            sets.Add((3, bar, PrSetKind.Warmup));
            var load = bar;
            foreach (var step in SearchSteps(seed))
            {
                load += step;
                sets.Add((1, load, sets.Count == 1 ? PrSetKind.Attempt : PrSetKind.Example));
            }
        }
        else
        {
            sets.Add((10, bar, PrSetKind.Warmup));
            var load = bar;
            foreach (var step in SearchSteps(seed))
            {
                load += step;
                sets.Add((3, load, sets.Count == 1 ? PrSetKind.Attempt : PrSetKind.Example));
            }
        }

        return new PrAttempt(PrBasis.FirstPr, seed.Drop ? 1 : 3, seed.Drop, WithRests(sets, OpenRestSeconds, warmupRest: OpenRestSeconds), null, null, null, null, null);
    }

    /// <summary>The kg added from one set of the search drawn as an example to the next, the first from the empty bar.</summary>
    private static decimal[] SearchSteps(SeedMovement seed) => seed.Drop ? [10m, 10m, 5m, 2.5m]
        : FirstPrSearch.LowerBody(seed) ? [10m, 10m, 10m, 5m, 2.5m]
        : [5m, 5m, 5m, 2.5m, 2.5m];

    /// <summary>The rest before an attempt at a PR with a record behind it, in seconds.</summary>
    public static int AttemptRest(SeedMovement seed, int reps) => seed.Drop ? 120 : reps == 1 ? 180 : 240;

    private static decimal OneRepKg(decimal load, int reps) => reps == 1 ? load : load * (30 + reps) / 30;

    /// <summary>1 min 30 before a warm-up set, the attempts' rest before any other; none after the last set.</summary>
    private static IReadOnlyList<PrSet> WithRests(List<(int Reps, decimal LoadKg, PrSetKind Kind)> sets, int rest, int warmupRest = WarmupRestSeconds) =>
        [.. sets.Select((s, i) => new PrSet(s.Reps, s.LoadKg, s.Kind, i == sets.Count - 1 ? 0 : sets[i + 1].Kind == PrSetKind.Warmup ? warmupRest : rest))];
}
