namespace Chalker.Domain;

/// <summary>
/// A load to go on for a lift the athlete has no record of at a rep count (ADR 0045, <c>lift-links.md</c>), rounded down to
/// 2.5 kg. <see cref="From"/> is the lift it comes from, the lift itself when it is converted from the athlete's own record at
/// another rep count (<see cref="FromReps"/>).
/// </summary>
public sealed record LiftEstimate(decimal LoadKg, Movement From, int FromReps, bool FromAnotherLift);

/// <summary>
/// The estimate of a lift at a rep count, from the athlete's records (#547, ADR 0045). Never stored. Own records first, then
/// at most one link from another lift, never two in a row ("a converted value is never converted again", ADR 0020).
/// </summary>
public static class LiftEstimates
{
    /// <summary>The empty bar: no estimate is lighter.</summary>
    public const decimal Bar = 20m;

    private const decimal Step = 2.5m;

    /// <summary>Expected error of a link (<c>lift-links.md</c>): A variant of the same lift, B same family, C across families, D no evidence.</summary>
    private enum ErrorClass
    {
        A,
        B,
        C,
        D,
    }

    /// <summary>The lifts whose links have no evidence: they are never estimated from another lift, and go to the first-PR search.</summary>
    private static readonly HashSet<string> NoLink = ["sots press", "muscle clean", "hang power snatch", "hip thrust"];

    /// <summary>The class of each lift of the clean family against the clean; a link inside the family has the worse of its two.</summary>
    private static readonly Dictionary<string, ErrorClass> FamilyClass = new()
    {
        ["clean"] = ErrorClass.A,
        ["squat clean"] = ErrorClass.A,
        ["power clean"] = ErrorClass.A,
        ["hang clean"] = ErrorClass.B,
        ["hang power clean"] = ErrorClass.D,
        ["muscle clean"] = ErrorClass.D,
    };

    /// <summary>The links across families, at the low end of their range, in the one direction listed: (to, from, to = from × ratio).</summary>
    private static readonly (string To, string From, decimal Ratio, ErrorClass Class)[] Links =
    [
        ("clean", "front squat", 0.80m, ErrorClass.C),
        ("clean", "back squat", 0.68m, ErrorClass.C),
        ("snatch", "clean and jerk", 0.78m, ErrorClass.C),
        ("snatch", "clean", 0.76m, ErrorClass.C),
        ("overhead squat", "snatch", 1.05m, ErrorClass.C),
        ("thruster", "clean and jerk", 0.90m, ErrorClass.B),
        ("deadlift", "back squat", 1.15m, ErrorClass.C),
        ("back squat", "deadlift", 1m / 1.15m, ErrorClass.C),
        ("strict press", "push press", 1m / 1.30m, ErrorClass.B),
        ("strict press", "bench press", 0.65m, ErrorClass.B),
    ];

    /// <param name="lift">The lift to estimate.</param>
    /// <param name="reps">The rep count the load is wanted at: 1, 3 or 5.</param>
    /// <param name="lifts">The lifts of the catalogue of the database, the sources a link may come from.</param>
    /// <param name="records">One athlete's records, any lifts and rep counts.</param>
    /// <param name="asOf">Only records performed on or before this date count.</param>
    /// <returns>Null when there is nothing to estimate from, and for a lift whose links have no evidence.</returns>
    public static LiftEstimate? Of(Movement lift, int reps, IEnumerable<Movement> lifts, IEnumerable<RepMaxRecord> records, MovementCatalogue catalogue, DateOnly asOf)
    {
        var all = records.Where(r => r.PerformedOn <= asOf).ToList();
        if (Own(lift, all, asOf) is { } own)
        {
            return new LiftEstimate(Down(own.LoadKg, reps), lift, own.Record.Reps, FromAnotherLift: false);
        }

        if (!lift.IsSeeded || catalogue.Find(lift.NameKey) is not { } seed || NoLink.Contains(lift.NameKey))
        {
            return null;
        }

        var candidates = new List<(ErrorClass Class, DateOnly On, decimal Max, Movement From, OneRepMax Source)>();
        foreach (var source in lifts.Where(l => l.Id != lift.Id && l.IsSeeded && catalogue.Find(l.NameKey) is not null))
        {
            var sourceSeed = catalogue.Find(source.NameKey)!;
            if (Link(seed, sourceSeed) is not { } link || Own(source, all, asOf) is not { } max)
            {
                continue;
            }

            candidates.Add((link.Class, max.Record.PerformedOn, max.LoadKg * link.Ratio, source, max));
        }

        // The smallest error class, then the most recent record, then the lower estimate.
        return candidates.OrderBy(c => c.Class).ThenByDescending(c => c.On).ThenBy(c => c.Max)
            .Select(c => new LiftEstimate(Down(c.Max, reps), c.From, c.Source.Record.Reps, FromAnotherLift: true))
            .FirstOrDefault();
    }

    /// <summary>The 1RM of a lift from its own records, as ADR 0020 converts them (3RM × 1.1, 5RM × 7/6): no other lift is involved.</summary>
    private static OneRepMax? Own(Movement lift, IReadOnlyList<RepMaxRecord> records, DateOnly asOf) =>
        OneRepMaxes.Of(lift.Id, records, new Dictionary<Guid, decimal>(), asOf);

    /// <summary>The ratio from a source lift to the target lift and the class of the link; null when the source cannot estimate it.</summary>
    private static (decimal Ratio, ErrorClass Class)? Link(SeedMovement target, SeedMovement source)
    {
        var (to, from) = (Movement.KeyOf(target.Name), Movement.KeyOf(source.Name));
        if (target.Family is not null && target.Family == source.Family && target.MaxRatio is { } toRatio && source.MaxRatio is { } fromRatio)
        {
            var worst = (ErrorClass)Math.Max((int)FamilyClass.GetValueOrDefault(to, ErrorClass.C), (int)FamilyClass.GetValueOrDefault(from, ErrorClass.C));
            return (toRatio / fromRatio, worst);
        }

        foreach (var link in Links)
        {
            if (link.To == to && link.From == from)
            {
                return (link.Ratio, link.Class);
            }
        }

        return null;
    }

    /// <summary>A 1RM taken back to the rep count (Epley, ADR 0020) and rounded down to 2.5 kg, at least the empty bar.</summary>
    private static decimal Down(decimal oneRepMaxKg, int reps) =>
        Math.Max(Math.Floor((reps == 1 ? oneRepMaxKg : oneRepMaxKg * 30 / (30 + reps)) / Step) * Step, Bar);

    /// <summary>A load rounded to the nearest 2.5 kg, never under the empty bar (ADR 0045).</summary>
    public static decimal Round(decimal loadKg) => Math.Max(Math.Round(loadKg / Step, MidpointRounding.AwayFromZero) * Step, Bar);
}
