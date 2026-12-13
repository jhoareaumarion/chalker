using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>How a goal is written: short on a node of the tree, in full on the skill page.</summary>
internal static class SkillGoalText
{
    public static string Short(this IStringLocalizer<Resources.Skills> text, SkillGoal goal) => Write(text, "Short", goal);

    public static string Long(this IStringLocalizer<Resources.Skills> text, SkillGoal goal) => Write(text, "Long", goal);

    private static string Write(IStringLocalizer<Resources.Skills> text, string length, SkillGoal goal) =>
        text[$"Goal.{length}.{goal.Unit}.{(goal.Amount == 1 ? "One" : "Other")}", goal.Amount].Value;
}
