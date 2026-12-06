namespace Chalker.Domain;

/// <summary>
/// An entry of the shared movement catalogue (ADR 0013). A lift is a movement with <see cref="IsLift"/> set:
/// only lifts appear on the lift screens and hold rep-max records.
/// </summary>
public sealed class Movement
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 60;

    private Movement(Guid id, string name, bool isLift, Guid? createdByAthleteId, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        NameKey = KeyOf(name);
        IsLift = isLift;
        CreatedByAthleteId = createdByAthleteId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    /// <summary>Displayed as entered, in English.</summary>
    public string Name { get; private set; }

    /// <summary>The name trimmed and case-folded; unique across all movements.</summary>
    public string NameKey { get; private set; }

    public bool IsLift { get; private set; }

    /// <summary>Null for a seeded movement. Never displayed (#27); kept for the operator.</summary>
    public Guid? CreatedByAthleteId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A movement of the seed file, inserted by the <c>migrate</c> step.</summary>
    public static Movement Seeded(string name, bool isLift, DateTimeOffset now)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid movement name.", nameof(name));
        }

        return new Movement(Guid.CreateVersion7(now), name.Trim(), isLift, null, now);
    }

    /// <summary>A movement an athlete adds (#27): shared with everyone, its author kept for the operator only.</summary>
    public static Movement AddedBy(Guid athleteId, string name, bool isLift, DateTimeOffset now)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException($"'{name}' is not a valid movement name.", nameof(name));
        }

        return new Movement(Guid.CreateVersion7(now), name.Trim(), isLift, athleteId, now);
    }

    /// <summary>The uniqueness key: trimmed, case-insensitive (ADR 0007).</summary>
    public static string KeyOf(string name) => name.Trim().ToLowerInvariant();

    public static bool IsValidName(string? name) =>
        name is not null && name.Trim().Length is >= NameMinLength and <= NameMaxLength;
}
