using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Skills;

/// <summary>How a level of a skill is written (#15).</summary>
internal static class SkillLevelText
{
    /// <summary>The word of a state. The first level of a hold, a walk or a climb is not a "rep".</summary>
    public static string State(this IStringLocalizer<Resources.Skills> text, Skill skill, SkillState state) =>
        state == SkillState.FirstRep ? text.FirstLevel("State.FirstRep", skill) : text[$"State.{state}"].Value;

    /// <summary>A text about the first level, in the words of the skill's unit.</summary>
    public static string FirstLevel(this IStringLocalizer<Resources.Skills> text, string key, Skill skill) =>
        text[skill.Goal?.Unit is SkillGoalUnit.Seconds or SkillGoalUnit.Metres or SkillGoalUnit.Climbs ? $"{key}.{skill.Goal.Unit}" : key].Value;

    /// <summary>A set of this skill: "5 reps", "10 s".</summary>
    public static string Set(this IStringLocalizer<Resources.Skills> text, Skill skill, int level) =>
        text.Short(new SkillGoal(level, skill.Goal?.Unit ?? SkillGoalUnit.Reps));

    /// <summary>The best set against the goal: "5/10 reps".</summary>
    public static string Fraction(this IStringLocalizer<Resources.Skills> text, Skill skill, int level) =>
        $"{level}/{text.Set(skill, skill.Full)}";

    /// <summary>What the slider says at each position, from "not yet" to the goal.</summary>
    public static IEnumerable<string> SliderWords(this IStringLocalizer<Resources.Skills> text, Skill skill) =>
        skill.Levels.Select(level => text["Level.Words", text.State(skill, SkillProgress.StateAt(skill, level)), text.Set(skill, level)].Value)
            .Prepend(text["Level.None"].Value);
}
