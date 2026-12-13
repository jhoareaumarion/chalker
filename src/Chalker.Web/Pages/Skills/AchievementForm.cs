using Chalker.Domain;

namespace Chalker.Web.Pages.Skills;

/// <summary>The date and note fields, on the skill page and on the page that changes them.</summary>
public sealed record AchievementForm(DateOnly? Date, string? Note, DateOnly Today, IReadOnlyList<SkillAchievementError> Errors);
