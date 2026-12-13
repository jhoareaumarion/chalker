using Chalker.Domain;

namespace Chalker.Web.Pages.Skills;

/// <summary>One skill in a list: its state badge, its name and a second line.</summary>
/// <param name="Detail">The line under the name, or null.</param>
/// <param name="ShowState">Print the state word; otherwise only screen readers get it and the legend names the badges.</param>
public sealed record SkillRow(Skill Skill, SkillState State, string? Detail, bool ShowState);
