namespace Chalker.Domain;

/// <summary>
/// A PR to attempt the athlete ignored (#874, ADR 0060): a lift and a rep count, hidden until a set gives an estimate
/// higher than <see cref="EstimateKg"/>. One row per athlete, lift and rep count; ignoring again replaces the estimate.
/// </summary>
public sealed class PrAttemptDismissal
{
    /// <summary>For EF Core, which reads the properties.</summary>
    private PrAttemptDismissal()
    {
    }

    public PrAttemptDismissal(Guid movementId, int reps, decimal estimateKg, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        MovementId = movementId;
        Reps = (short)reps;
        EstimateKg = estimateKg;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid MovementId { get; private set; }

    /// <summary>1, 3 or 5.</summary>
    public short Reps { get; private set; }

    /// <summary>The estimate that was ignored.</summary>
    public decimal EstimateKg { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Ignoring again, with a higher estimate: the new one takes the place.</summary>
    public void Ignore(decimal estimateKg, DateTimeOffset now)
    {
        EstimateKg = estimateKg;
        CreatedAt = now;
    }
}
