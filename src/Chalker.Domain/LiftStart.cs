namespace Chalker.Domain;

/// <summary>Where the 1RM a Renfo for a lift is loaded from comes from (ADR 0046): the order of the members is the order of preference.</summary>
public enum LiftStartKind
{
    /// <summary>The athlete's own record (or one of a related lift, converted as ADR 0020 says): a PR, or an estimate when converted.</summary>
    Own,

    /// <summary>An estimate from another lift of the PR session (<see cref="LiftEstimates"/>).</summary>
    Estimate,

    /// <summary>A starting base, easy for a beginner (<see cref="LiftStart.Base"/>): never a 1RM, never stored.</summary>
    Base,
}

/// <summary>
/// The 1RM a chosen lift of a Renfo is loaded from, and what it is. <see cref="Own"/> is set when the athlete has a record,
/// <see cref="From"/> names the lift an estimate comes from.
/// </summary>
public sealed record LiftStartMax(decimal LoadKg, LiftStartKind Kind, OneRepMax? Own, string? From)
{
    /// <summary>The athlete's PR at 1 rep, not converted: what the app calls a 1RM elsewhere.</summary>
    public bool IsRecord => Own is { Source: OneRepMaxSource.Recorded, Converted: false };

    /// <summary>The sign shown with it: a PR for any own record, an estimate for a converted one or from another lift, a base.</summary>
    public bool IsEstimate => Kind == LiftStartKind.Estimate || Own is { Converted: true };
}

/// <summary>
/// The 1RM a Renfo for a lift starts from (#681, ADR 0046), the first of: the athlete's own record; the estimate the PR
/// session makes from another lift; a starting base for a beginner. Nothing is stored: the estimate and the base are for the
/// chosen lift of the proposal only, never a PR, a 1RM or a record elsewhere.
/// </summary>
public static class LiftStart
{
    /// <summary>By lift name key, the base in kg for « Homme » and « Femme » (the owner's convention, 2026-12-18, not research).</summary>
    private static readonly Dictionary<string, (decimal Men, decimal Women)> Bases = new()
    {
        ["deadlift"] = (50m, 35m),
        ["sumo deadlift"] = (50m, 35m),
        ["back squat"] = (40m, 25m),
        ["front squat"] = (35m, 20m),
        ["bench press"] = (35m, 20m),
        ["push press"] = (30m, 20m),
        ["push jerk"] = (30m, 20m),
        ["split jerk"] = (30m, 20m),
        ["clean"] = (30m, 20m),
        ["squat clean"] = (30m, 20m),
        ["power clean"] = (30m, 20m),
        ["clean and jerk"] = (30m, 20m),
        ["strict press"] = (25m, 17.5m),
        ["snatch"] = (25m, 17.5m),
        ["power snatch"] = (25m, 17.5m),
    };

    /// <summary>The starting base of a lift in kg; the « Femme » column for « Homme » unchosen. Null for a lift with none.</summary>
    public static decimal? Base(string nameKey, Sex? sex) =>
        Bases.TryGetValue(nameKey, out var b) ? (sex == Sex.Men ? b.Men : b.Women) : null;

    /// <summary>
    /// The 1RM a Renfo loads <paramref name="lift"/> from, null only for a lift with no base (a lift the Renfo does not offer).
    /// </summary>
    /// <param name="lifts">The lifts of the database, the sources a record or an estimate may come from.</param>
    /// <param name="records">One athlete's records.</param>
    public static LiftStartMax? Of(
        Movement lift, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, MovementCatalogue catalogue, DateOnly today, Sex? sex)
    {
        if (OneRepMaxes.Of(lift.Id, records, catalogue.RatiosFor(lift, lifts), today) is { } own)
        {
            return new LiftStartMax(own.LoadKg, LiftStartKind.Own, own, own.Converted ? lifts.FirstOrDefault(m => m.Id == own.Record.MovementId)?.Name : null);
        }

        if (LiftEstimates.Of(lift, 1, lifts, records, catalogue, today) is { FromAnotherLift: true } estimate)
        {
            return new LiftStartMax(estimate.LoadKg, LiftStartKind.Estimate, null, estimate.From.Name);
        }

        return Base(lift.NameKey, sex) is { } kg ? new LiftStartMax(kg, LiftStartKind.Base, null, null) : null;
    }
}
