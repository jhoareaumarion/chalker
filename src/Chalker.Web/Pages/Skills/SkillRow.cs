using Chalker.Domain;

namespace Chalker.Web.Pages.Skills;

/// <summary>One skill in a list: its state badge, its name and a second line.</summary>
/// <param name="Detail">The line under the name, or null.</param>
/// <param name="ShowState">Print the state word; otherwise only screen readers get it and the legend names the badges.</param>
public sealed record SkillRow(Skill Skill, SkillState State, string? Detail, bool ShowState);

/// <summary>A prerequisite or a next skill in the mini-tree of a skill page.</summary>
/// <param name="PageFamily">The family of the page's skill: a node of another family also writes its family name.</param>
/// <param name="Pending">The link from this node is dashed: a prerequisite not yet achieved.</param>
public sealed record MiniNode(SkillRow Row, string PageFamily, bool Pending);

/// <summary>A family's progress drawn as a ring: in the family picker of the tree and on the tiles of the home page.</summary>
public sealed record Ring(int Achieved, int Total);

/// <summary>The class and icon that draw a state, everywhere the same.</summary>
public static class SkillLook
{
    public static (string Css, string Icon) Of(SkillState state) => state switch
    {
        SkillState.Achieved => ("is-achieved", "i-check"),
        SkillState.Available => ("is-available", "i-target"),
        _ => ("is-locked", "i-lock"),
    };
}
