namespace Chalker.Domain;

/// <summary>
/// The level an athlete reached on a skill (#37, #15): a full unlock when it is the goal. Only the current level is
/// kept, with its date and note. The skill is referred to by its catalogue key.
/// </summary>
public sealed class SkillAchievement
{
    public const int KeyMaxLength = 64;
    public const int NoteMaxLength = 300;

    /// <summary>For EF Core, which reads the properties.</summary>
    private SkillAchievement()
    {
    }

    private SkillAchievement(Guid id, string skillKey, int level, DateOnly achievedOn, string? note, DateTimeOffset now)
    {
        Id = id;
        SkillKey = skillKey;
        Level = level;
        AchievedOn = achievedOn;
        Note = note;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public string SkillKey { get; private set; } = "";

    /// <summary>The best unbroken set, in the unit of the skill's goal.</summary>
    public int Level { get; private set; }

    /// <summary>The date the current level was reached.</summary>
    public DateOnly AchievedOn { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Changes the date or the note (#37) with input already checked by <see cref="SkillAchievementInput.Validate"/>.</summary>
    public void Correct(SkillAchievementInput.Valid input, DateTimeOffset now)
    {
        AchievedOn = input.AchievedOn;
        Note = input.Note;
        UpdatedAt = now;
    }

    /// <summary>Another level replaces the current one, with its own date and note (#15).</summary>
    public void Reach(int level, SkillAchievementInput.Valid input, DateTimeOffset now)
    {
        Level = level;
        Correct(input, now);
    }

    /// <summary>An achievement from input already checked by <see cref="SkillAchievementInput.Validate"/>.</summary>
    public static SkillAchievement Create(string skillKey, int level, SkillAchievementInput.Valid input, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), skillKey, level, input.AchievedOn, input.Note, now);
}

/// <summary>What can be wrong with the form of an achievement. Codes, not sentences: the page picks the French text.</summary>
public enum SkillAchievementError
{
    DateRequired,
    DateInFuture,
    NoteTooLong,
}

/// <summary>The rules of the achievement form (#37).</summary>
public static class SkillAchievementInput
{
    public sealed record Valid(DateOnly AchievedOn, string? Note);

    /// <summary>A date not after <paramref name="today"/> and a note of up to 300 characters.</summary>
    public static (Valid? Value, IReadOnlyList<SkillAchievementError> Errors) Validate(DateOnly? achievedOn, string? note, DateOnly today)
    {
        var errors = new List<SkillAchievementError>();
        if (achievedOn is null)
        {
            errors.Add(SkillAchievementError.DateRequired);
        }
        else if (achievedOn > today)
        {
            errors.Add(SkillAchievementError.DateInFuture);
        }

        // A browser posts a line break as two characters and counts it as one.
        var text = string.IsNullOrWhiteSpace(note) ? null : note.ReplaceLineEndings("\n").Trim();
        if (text?.Length > SkillAchievement.NoteMaxLength)
        {
            errors.Add(SkillAchievementError.NoteTooLong);
        }

        return errors.Count > 0 ? (null, errors) : (new Valid(achievedOn!.Value, text), errors);
    }
}
