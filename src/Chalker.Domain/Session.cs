namespace Chalker.Domain;

/// <summary>One training session on a date, made of one or more parts (#26, ADR 0006).</summary>
public sealed class Session
{
    public const int TitleMaxLength = 100;
    public const int NotesMaxLength = 2000;

    /// <summary>For EF Core, which reads the properties.</summary>
    private Session()
    {
    }

    private Session(Guid id, DateOnly performedOn, string? title, string? notes, DateTimeOffset now)
    {
        Id = id;
        PerformedOn = performedOn;
        Title = title;
        Notes = notes;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public DateOnly PerformedOn { get; private set; }

    public string? Title { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Shown as "last modified" (#34).</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The parts, in no particular order: sort by <see cref="SessionPart.Position"/>.</summary>
    public List<SessionPart> Parts { get; private set; } = [];

    /// <summary>A session with one Free-form part, from input already checked by <see cref="SessionInput.Validate"/>.</summary>
    public static Session Create(SessionInput.Valid input, DateTimeOffset now)
    {
        var session = new Session(Guid.CreateVersion7(now), input.PerformedOn, input.Title, input.Notes, now);
        session.Parts.Add(SessionPart.FreeForm(Guid.CreateVersion7(now), session.Id, 0, input.Description));
        return session;
    }
}

/// <summary>The type of a part. Stored as text: <c>free_form</c>.</summary>
public enum PartType
{
    FreeForm,
}

/// <summary>Where a part came from. Stored as text: <c>manual</c>; <c>text</c> is reserved for the deferred paste (ADR 0008).</summary>
public enum PartSource
{
    Manual,
}

/// <summary>One block of a session (ADR 0006). Parts are replaced as a whole when the session is edited.</summary>
public sealed class SessionPart
{
    public const int DescriptionMaxLength = 2000;

    /// <summary>For EF Core, which reads the properties.</summary>
    private SessionPart()
    {
    }

    private SessionPart(Guid id, Guid sessionId, int position, PartType type, string description)
    {
        Id = id;
        SessionId = sessionId;
        Position = (short)position;
        Type = type;
        Description = description;
        SourceKind = PartSource.Manual;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid SessionId { get; private set; }

    /// <summary>0 to 9, unique within the session.</summary>
    public short Position { get; private set; }

    public PartType Type { get; private set; }

    /// <summary>The workout text as the athlete typed it; line breaks are kept.</summary>
    public string Description { get; private set; } = "";

    public PartSource SourceKind { get; private set; }

    /// <summary>The pasted text exactly as received; always null until the deferred paste ships (ADR 0008).</summary>
    public string? SourceText { get; private set; }

    public static SessionPart FreeForm(Guid id, Guid sessionId, int position, string description) =>
        new(id, sessionId, position, PartType.FreeForm, description);
}

/// <summary>What can be wrong with the session form. Codes, not sentences: the page picks the French text.</summary>
public enum SessionError
{
    DateRequired,
    DateInFuture,
    TitleTooLong,
    NotesTooLong,
    DescriptionRequired,
    DescriptionTooLong,
}

/// <summary>The rules of the session form (#26), on the values as typed.</summary>
public static class SessionInput
{
    public sealed record Valid(DateOnly PerformedOn, string? Title, string? Notes, string Description);

    /// <summary>
    /// Checks the date (not after <paramref name="today"/>), the title (up to 100 characters), the notes (up to 2000)
    /// and the Free-form description (1 to 2000). Line breaks arrive as CRLF from a browser and are kept as LF, so
    /// one line break counts as one character. Blank optional fields become null.
    /// </summary>
    public static (Valid? Value, IReadOnlyList<SessionError> Errors) Validate(DateOnly? performedOn, string? title, string? notes, string? description, DateOnly today)
    {
        var errors = new List<SessionError>();

        if (performedOn is null)
        {
            errors.Add(SessionError.DateRequired);
        }
        else if (performedOn > today)
        {
            errors.Add(SessionError.DateInFuture);
        }

        var titleText = Clean(title);
        if (titleText?.Length > Session.TitleMaxLength)
        {
            errors.Add(SessionError.TitleTooLong);
        }

        var notesText = Clean(notes);
        if (notesText?.Length > Session.NotesMaxLength)
        {
            errors.Add(SessionError.NotesTooLong);
        }

        var descriptionText = Clean(description);
        if (descriptionText is null)
        {
            errors.Add(SessionError.DescriptionRequired);
        }
        else if (descriptionText.Length > SessionPart.DescriptionMaxLength)
        {
            errors.Add(SessionError.DescriptionTooLong);
        }

        return errors.Count > 0
            ? (null, errors)
            : (new Valid(performedOn!.Value, titleText, notesText, descriptionText!), errors);
    }

    /// <summary>Line breaks as LF, surrounding blank space removed, and null for a blank value.</summary>
    private static string? Clean(string? text)
    {
        var cleaned = text?.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        return string.IsNullOrEmpty(cleaned) ? null : cleaned;
    }
}
