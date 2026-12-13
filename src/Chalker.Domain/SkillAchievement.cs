namespace Chalker.Domain;

/// <summary>A skill an athlete marked as achieved (#37). The skill is referred to by its catalogue key.</summary>
public sealed class SkillAchievement
{
    public const int KeyMaxLength = 64;
    public const int NoteMaxLength = 300;

    /// <summary>For EF Core, which reads the properties.</summary>
    private SkillAchievement()
    {
    }

    private SkillAchievement(Guid id, string skillKey, DateOnly achievedOn, string? note, DateTimeOffset now)
    {
        Id = id;
        SkillKey = skillKey;
        AchievedOn = achievedOn;
        Note = note;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public string SkillKey { get; private set; } = "";

    public DateOnly AchievedOn { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static SkillAchievement Create(string skillKey, DateOnly achievedOn, string? note, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), skillKey, achievedOn, note, now);
}
