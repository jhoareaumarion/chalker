namespace Chalker.Domain;

/// <summary>A rep-max result an athlete enters (#28): lift, reps, load, date. PR status is derived, never stored (ADR 0007).</summary>
public sealed class RepMaxRecord
{
    public const int NoteMaxLength = 300;

    /// <summary>The rep counts the screens offer (#28).</summary>
    public static readonly IReadOnlyList<int> RepChoices = [1, 3, 5];

    /// <summary>For EF Core, which reads the properties.</summary>
    private RepMaxRecord()
    {
    }

    private RepMaxRecord(Guid id, Guid movementId, int reps, decimal loadKg, DateOnly performedOn, string? note, DateTimeOffset now, Guid? sessionId, bool celebrate)
    {
        Id = id;
        SessionId = sessionId;
        MovementId = movementId;
        Reps = (short)reps;
        LoadKg = loadKg;
        PerformedOn = performedOn;
        Note = note;
        CreatedAt = now;
        UpdatedAt = now;
        NotifiedAt = celebrate ? null : now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    /// <summary>A movement that is a lift; the caller checks the flag (ADR 0013).</summary>
    public Guid MovementId { get; private set; }

    /// <summary>The session whose Force set made this record (#545, ADR 0045); null for a record entered by hand. Deleting the session deletes the record.</summary>
    public Guid? SessionId { get; private set; }

    public short Reps { get; private set; }

    public decimal LoadKg { get; private set; }

    public DateOnly PerformedOn { get; private set; }

    public string? Note { get; private set; }

    /// <summary>
    /// When the notification of 19:00 named this record (#567, ADR 0045); null until then. Only an automatic PR is
    /// celebrated: every other record is created already marked.
    /// </summary>
    public DateTimeOffset? NotifiedAt { get; private set; }

    /// <summary>Set once; the last tie-breaker of the PR rules.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Corrects the record (#40) with input already checked by <see cref="RepMaxInput.Validate"/>. The lift and
    /// <see cref="CreatedAt"/> do not change: creation stays the last tie-breaker of the PR rules.
    /// </summary>
    public void Correct(RepMaxInput.Valid input, DateTimeOffset now)
    {
        Reps = (short)input.Reps;
        LoadKg = input.LoadKg;
        PerformedOn = input.PerformedOn;
        Note = input.Note;
        UpdatedAt = now;
    }

    /// <summary>
    /// A record from input already checked by <see cref="RepMaxInput.Validate"/>. It is created already notified
    /// unless <paramref name="celebrate"/>, which only an automatic PR asks for (#567).
    /// </summary>
    public static RepMaxRecord Create(Guid movementId, RepMaxInput.Valid input, DateTimeOffset now, Guid? sessionId = null, bool celebrate = false) =>
        new(Guid.CreateVersion7(now), movementId, input.Reps, input.LoadKg, input.PerformedOn, input.Note, now, sessionId, celebrate);
}

/// <summary>What can be wrong with the record form. Codes, not sentences: the page picks the French text.</summary>
public enum RepMaxError
{
    LiftRequired,
    RepsRequired,
    LoadRequired,
    LoadNotANumber,
    LoadTooPrecise,
    LoadOutOfRange,
    DateRequired,
    DateInFuture,
    NoteTooLong,
}

/// <summary>The rules of the record form (#28), on the values as typed.</summary>
public static class RepMaxInput
{
    public sealed record Valid(int Reps, decimal LoadKg, DateOnly PerformedOn, string? Note);

    /// <summary>
    /// Checks reps (1, 3 or 5), load (greater than 0, at most 500, up to 2 decimals, comma or point), date
    /// (not after <paramref name="today"/>) and note (up to 300 characters). Returns the valid values or the errors.
    /// </summary>
    public static (Valid? Value, IReadOnlyList<RepMaxError> Errors) Validate(int? reps, string? load, DateOnly? performedOn, string? note, DateOnly today)
    {
        var errors = new List<RepMaxError>();

        if (reps is null || !RepMaxRecord.RepChoices.Contains(reps.Value))
        {
            errors.Add(RepMaxError.RepsRequired);
        }

        var loadKg = 0m;
        var loadText = load?.Trim() ?? "";
        if (loadText.Length == 0)
        {
            errors.Add(RepMaxError.LoadRequired);
        }
        else
        {
            (loadKg, var problem) = Kilograms.Parse(loadText);
            if (problem is { } p)
            {
                errors.Add(p switch
                {
                    Kilograms.Problem.NotANumber => RepMaxError.LoadNotANumber,
                    Kilograms.Problem.OutOfRange => RepMaxError.LoadOutOfRange,
                    _ => RepMaxError.LoadTooPrecise,
                });
            }
        }

        if (performedOn is null)
        {
            errors.Add(RepMaxError.DateRequired);
        }
        else if (performedOn > today)
        {
            errors.Add(RepMaxError.DateInFuture);
        }

        var noteText = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (noteText?.Length > RepMaxRecord.NoteMaxLength)
        {
            errors.Add(RepMaxError.NoteTooLong);
        }

        return errors.Count > 0 ? (null, errors) : (new Valid(reps!.Value, loadKg, performedOn!.Value, noteText), errors);
    }
}
