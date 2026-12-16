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

    /// <summary>
    /// Null for a seeded movement, and once its author has reset their account (#554). Never displayed (#27); kept for the operator, and kept when the seed completes
    /// the movement (<see cref="CompletedAt"/>).
    /// </summary>
    public Guid? CreatedByAthleteId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// When the seed file took in a movement an athlete added (#429, ADR 0040): from then on the seed holds its data.
    /// Null for a seeded movement and for one the seed does not hold. Its author stays recorded.
    /// </summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>When the author's devices were sent the notice that the seed completed it (#430). Set once, before sending.</summary>
    public DateTimeOffset? CompletionNotifiedAt { get; private set; }

    /// <summary>When the author dismissed the home page message that the seed completed it (#430).</summary>
    public DateTimeOffset? CompletionSeenAt { get; private set; }

    /// <summary>
    /// True when the seed file holds this movement: it was seeded, or the seed has since completed it.
    /// Only such a movement takes its family, group, muscles, implements and figure from the catalogue.
    /// </summary>
    public bool IsSeeded => CreatedByAthleteId is null || CompletedAt is not null;

    /// <summary>
    /// Records that the seed now holds this movement an athlete added. Its name, lift flag and author are kept.
    /// Does nothing for a movement that is already seeded.
    /// </summary>
    public void Complete(DateTimeOffset now)
    {
        if (IsSeeded)
        {
            return;
        }

        CompletedAt = now;
    }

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
