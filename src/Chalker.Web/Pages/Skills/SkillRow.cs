using Chalker.Domain;

namespace Chalker.Web.Pages.Skills;

/// <summary>One skill in a list: its state badge, its name and a second line.</summary>
/// <param name="Detail">The line under the name, or null.</param>
/// <param name="ShowState">Print the state word; otherwise only screen readers get it and the legend names the badges.</param>
public sealed record SkillRow(Skill Skill, SkillState State, string? Detail, bool ShowState, int? Level = null);

/// <summary>A prerequisite or a next skill in the mini-tree of a skill page.</summary>
/// <param name="PageSkillset">The skillset of the page's skill: a node of another skillset also writes its skillset name.</param>
/// <param name="Pending">The link from this node is dashed: a prerequisite not yet achieved.</param>
public sealed record MiniNode(SkillRow Row, string PageSkillset, bool Pending);

/// <summary>A skillset's progress drawn as a ring: in the skillset picker of the tree and on the tiles of the home page.</summary>
/// <param name="Started">The skills with a level below their goal.</param>
public sealed record Ring(int Achieved, int Total, int Started);

/// <summary>The badge of a state; a started skill writes its best set in it.</summary>
public sealed record StateBadge(SkillState State, int? Level);

/// <summary>The class and icon that draw a state, everywhere the same. A started state has no icon: its badge holds a number.</summary>
public static class SkillLook
{
    public static (string Css, string? Icon) Of(SkillState state) => state switch
    {
        SkillState.Achieved => ("is-achieved", "i-check"),
        SkillState.Available => ("is-available", "i-target"),
        SkillState.InProgress => ("is-progress", null),
        SkillState.FirstRep => ("is-first", null),
        _ => ("is-locked", "i-lock"),
    };
}
