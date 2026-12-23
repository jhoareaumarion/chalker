using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The form of an achievement, and an achievement made or changed from it: <see cref="SkillAchievement"/>.</summary>
internal sealed class SkillAchievements : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 12);
    private static readonly DateTimeOffset Later = new(2026, 12, 12, 19, 0, 0, TimeSpan.Zero);

    protected override IEnumerable<Case> Cases()
    {
        yield return new("The limits", new { }, () => new { key = SkillAchievement.KeyMaxLength, note = SkillAchievement.NoteMaxLength });

        yield return Validate("Today without a note", Today, null);
        yield return Validate("The day before", Today.AddDays(-1), "Propre");
        yield return Validate("The day after", Today.AddDays(1), null);
        yield return Validate("No date", null, "Propre");
        yield return Validate("An empty note", Today, "");
        yield return Validate("A note of spaces and line breaks", Today, " \t\r\n\u0085 ");
        yield return Validate("A note with spaces around it", Today, "  Propre \n");
        yield return Validate("A byte order mark is not a space", Today, "\uFEFF");
        yield return Validate("Every line ending", Today, "a\r\nb\rc\nd\fe\u0085f\u2028g\u2029h\vi\n\rj");
        yield return Validate("A note of 300 characters", Today, new string('x', 300));
        yield return Validate("A note of 301 characters", Today, new string('x', 301));
        yield return Validate("A line break of two characters counts as one", Today, new string('x', 149) + "\r\n" + new string('x', 150));
        yield return Validate("300 characters once trimmed", Today, " " + new string('x', 300) + "\r\n");
        yield return Validate("Characters outside the basic plane count twice", Today, string.Concat(Enumerable.Repeat("\U0001F4AA", 151)));
        yield return Validate("No date and a note too long", null, new string('x', 301));
        yield return Validate("A date to come and a note too long", Today.AddDays(30), new string('x', 301));

        var input = new SkillAchievementInput.Valid(Today, "Propre");
        yield return new("A new achievement", new { skillKey = "ring-row", level = 5, input, now = MadeUp.Created },
            () => SkillAchievement.Create("ring-row", 5, input, MadeUp.Created));

        var corrected = Achievement();
        yield return new("A date and a note corrected", new { achievement = corrected, input, now = Later }, () =>
        {
            corrected.Correct(input, Later);
            return corrected;
        });

        var reached = Achievement();
        var next = new SkillAchievementInput.Valid(Today, null);
        yield return new("Another level with its date and note", new { achievement = reached, level = 8, input = next, now = Later }, () =>
        {
            reached.Reach(8, next, Later);
            return reached;
        });
    }

    private static SkillAchievement Achievement() =>
        SkillAchievement.Create("ring-row", 3, new(Today.AddDays(-20), "Avant"), MadeUp.Created);

    private static Case Validate(string name, DateOnly? achievedOn, string? note) =>
        new(name, new { achievedOn, note, today = Today }, () =>
        {
            var (value, errors) = SkillAchievementInput.Validate(achievedOn, note, Today);
            return new { value, errors };
        });
}
