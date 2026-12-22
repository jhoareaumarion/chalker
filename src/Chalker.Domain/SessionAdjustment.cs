namespace Chalker.Domain;

/// <summary>What an adjustment changed (#909).</summary>
public enum AdjustedWhat
{
    /// <summary>A load, in kg.</summary>
    Load,

    /// <summary>The reps of a set.</summary>
    Reps,

    /// <summary>The rounds of a For Time, or of one of its blocks.</summary>
    Rounds,

    /// <summary>The duration of an AMRAP or the cap of a For Time, in seconds.</summary>
    Duration,

    /// <summary>The intervals of an EMOM.</summary>
    Intervals,
}

/// <summary>
/// A value of a plan an adjustment changed, from <see cref="From"/> to <see cref="To"/>, on a part and, for a load or
/// reps, on a movement.
/// </summary>
public sealed record AdjustedValue(SessionPart Part, Guid? MovementId, AdjustedWhat What, decimal From, decimal To);

/// <summary>
/// The suggestion of the nights applied to a planned session before its run (#909, ADR 0061 section 5). Nothing is
/// saved here: the run follows the plan as adjusted, as if it had been written so, and it is saved as done. The
/// conventions are constants, listed in docs/reference/session-preparation.md.
/// </summary>
public static class SessionAdjustment
{
    /// <summary>Loads and the volume of a WOD are lightened by about this share.</summary>
    public const decimal Share = 0.25m;

    /// <summary>The easy minutes of an active recovery.</summary>
    public const int RecoveryMinutes = 20;

    /// <summary>A barbell load, or a load without a standard, goes down to a multiple of this below.</summary>
    public const decimal LoadStepKg = 2.5m;

    /// <summary>A timed WOD goes down to a whole number of these seconds: a minute.</summary>
    public const int DurationStepSeconds = 60;

    /// <summary>
    /// Lightens <paramref name="session"/>, a plan, in place: the loads of its Force and Renfo parts and the volume of
    /// its WODs, or only the WODs when <paramref name="wodOnly"/> (a short night alone). A warm-up part is kept. The
    /// loads of a WOD are kept: its volume is what goes down. <paramref name="standardOf"/> tells the standard list a
    /// line's load takes (a dumbbell, a kettlebell), null for a load counted in plates. Returns what changed, once each.
    /// </summary>
    public static IReadOnlyList<AdjustedValue> Lighten(Session session, bool wodOnly, Func<PartMovement, StandardKind?> standardOf)
    {
        var changes = new List<AdjustedValue>();
        foreach (var part in session.Parts.Where(p => !p.IsWarmup).OrderBy(p => p.Position))
        {
            var before = changes.Count;
            switch (part)
            {
                case StrengthPart strength when !wodOnly:
                    foreach (var set in strength.Sets.OrderBy(s => s.Position))
                    {
                        var load = Plates(set.LoadKg);
                        Note(changes, part, set.MovementId, AdjustedWhat.Load, set.LoadKg, load);
                        set.Lighten(load);
                    }

                    break;
                case AccessoryPart when !wodOnly:
                    foreach (var line in Ordered(part))
                    {
                        if (line.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg) is { } kg)
                        {
                            var load = standardOf(line) is { } kind ? Standard(kg.Value, Standards.Values(kind)) : Plates(kg.Value);
                            Note(changes, part, line.MovementId, AdjustedWhat.Load, kg.Value, load);
                            kg.Lessen(load);
                        }
                    }

                    break;
                case AmrapPart amrap:
                    var duration = Minutes(amrap.DurationSeconds);
                    Note(changes, part, null, AdjustedWhat.Duration, amrap.DurationSeconds, duration);
                    amrap.Shorten(duration);
                    break;
                case EmomPart emom:
                    var intervals = Fewer(emom.IntervalCount);
                    Note(changes, part, null, AdjustedWhat.Intervals, emom.IntervalCount, intervals);
                    emom.Shorten(intervals);
                    break;
                case ForTimePart forTime:
                    FewerRounds(forTime, changes);
                    if (forTime.TimeCapSeconds is { } cap)
                    {
                        var shorter = Minutes(cap);
                        Note(changes, part, null, AdjustedWhat.Duration, cap, shorter);
                        forTime.Shorten(shorter);
                    }

                    break;
            }

            // A WOD lightened is no longer the benchmark it was an attempt of.
            if (changes.Count > before && SessionRun.IsWod(part))
            {
                part.Unmark();
            }
        }

        return [.. changes.Distinct()];
    }

    /// <summary>
    /// Replaces the parts of <paramref name="session"/>, a plan, by an active recovery of about
    /// <see cref="RecoveryMinutes"/> easy minutes, a Free-form part saying <paramref name="description"/>.
    /// </summary>
    public static void Recover(Session session, string description) => session.ReplacePartsWith(new FreeFormPart(description));

    /// <summary>A barbell load, or one without a standard: −25 %, down to a multiple of 2.5 kg, never under 2.5 kg.</summary>
    public static decimal Plates(decimal load)
    {
        if (load <= LoadStepKg)
        {
            return load;
        }

        return Math.Max(LoadStepKg, decimal.Floor(load * (1 - Share) / LoadStepKg) * LoadStepKg);
    }

    /// <summary>
    /// A dumbbell or a kettlebell: the standard just below the load lightened by 25 %, else the lightest one under the
    /// load; a load at or under the lightest standard stays.
    /// </summary>
    public static decimal Standard(decimal load, IReadOnlyList<decimal> standards)
    {
        var target = load * (1 - Share);
        return standards.Where(s => s <= target).DefaultIfEmpty().Max() is var below and > 0 ? below
            : standards.Where(s => s < load).DefaultIfEmpty().Min() is var lightest and > 0 ? lightest
            : load;
    }

    /// <summary>Reps, rounds or intervals: −25 %, down to the whole number, never under 1.</summary>
    public static int Fewer(int count) => count <= 1 ? count : Math.Max(1, (int)decimal.Floor(count * (1 - Share)));

    /// <summary>A timed WOD: −25 %, down to the whole minute, never under a minute; one of a minute or less stays.</summary>
    public static int Minutes(int seconds) => seconds <= DurationStepSeconds
        ? seconds
        : Math.Max(DurationStepSeconds, (int)decimal.Floor(seconds * (1 - Share) / DurationStepSeconds) * DurationStepSeconds);

    // The rounds of a For Time: those of each block, or its count; one round done once has fewer reps on each line.
    private static void FewerRounds(ForTimePart part, List<AdjustedValue> changes)
    {
        if (part.BlockRounds is { } blocks)
        {
            foreach (var rounds in blocks)
            {
                Note(changes, part, null, AdjustedWhat.Rounds, rounds, Fewer(rounds));
            }

            part.RoundBlocks([.. blocks.Select(rounds => (short)Fewer(rounds))]);
            return;
        }

        if (part.Times > 1)
        {
            Note(changes, part, null, AdjustedWhat.Rounds, part.Times, Fewer(part.Times));
            part.Repeat(Fewer(part.Times));
            return;
        }

        foreach (var line in Ordered(part).Where(line => line.Reps is not null))
        {
            var reps = Fewer(line.Reps!.Value);
            Note(changes, part, line.MovementId, AdjustedWhat.Reps, line.Reps.Value, reps);
            line.Lessen(reps);
        }
    }

    private static IEnumerable<PartMovement> Ordered(SessionPart part) => part.Movements.OrderBy(m => m.Position).ThenBy(m => m.SetPosition);

    private static void Note(List<AdjustedValue> changes, SessionPart part, Guid? movement, AdjustedWhat what, decimal from, decimal to)
    {
        if (from != to)
        {
            changes.Add(new AdjustedValue(part, movement, what, from, to));
        }
    }
}
