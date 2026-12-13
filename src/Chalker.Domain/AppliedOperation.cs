namespace Chalker.Domain;

/// <summary>
/// A change already applied, known by the identifier the phone gave it, so that sending it again changes nothing
/// (#195, ADR 0025). Rows are kept: what waits on a phone can be old.
/// </summary>
public sealed class AppliedOperation
{
    /// <summary>For EF Core, which reads the properties.</summary>
    private AppliedOperation()
    {
    }

    public AppliedOperation(Guid id, DateTimeOffset now)
    {
        Id = id;
        AppliedAt = now;
    }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid Id { get; private set; }

    public DateTimeOffset AppliedAt { get; private set; }
}
