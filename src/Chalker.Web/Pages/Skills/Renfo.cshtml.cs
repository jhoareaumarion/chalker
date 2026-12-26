using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// The choices of a planned Renfo (#204): 1 or 2 skillsets, then 1 or 2 skills in each, among those not locked (#297). The achieved
/// ones are shown on request only. A skillset none of whose skills is offered is not shown (#353).
/// Each step is a GET form; a complete choice leads to the proposal.
/// </summary>
[Changes]
internal sealed class RenfoModel(ChalkerDbContext db, SkillCatalogue catalogue, PlaceCatalogue places) : PageModel
{
    public const string SkillsStep = "skills";

    public const string ProposeStep = "propose";

    /// <summary>A skillset of step 1.</summary>
    public sealed record SkillsetChoice(string Key, int Achieved, int Started, int Total, bool Checked);

    /// <summary>A skillset of step 2, with the skills it offers.</summary>
    public sealed record SkillChoices(string Skillset, IReadOnlyList<SkillRow> Skills);

    public IReadOnlyList<SkillsetChoice> Skillsets { get; private set; } = [];

    /// <summary>Step 2 when not empty, else step 1.</summary>
    public IReadOnlyList<SkillChoices> Chosen { get; private set; } = [];

    public IReadOnlyList<string> Picked { get; private set; } = [];

    /// <summary>Step 2 also shows the achieved skills.</summary>
    public bool ShowAchieved { get; private set; }

    /// <summary>The default area of step 2: the main floor of CrossFit MVP, where nothing is left out.</summary>
    public const string DefaultArea = "mvp-floor";

    /// <summary>The training places, for the choice of step 2.</summary>
    public IReadOnlyList<TrainingPlace> Places => places.All;

    /// <summary>The area picked in step 2.</summary>
    public string Area { get; private set; } = DefaultArea;

    /// <summary>The choice just submitted breaks a rule.</summary>
    public bool Refused { get; private set; }

    /// <param name="family">The name of <paramref name="skillset"/> before #350: an address kept from then still works.</param>
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "skillset")] List<string> skillset, [FromQuery(Name = "family")] List<string> family,
        [FromQuery(Name = "skill")] List<string> skill, string? step, bool achieved, string? area)
    {
        Area = area ?? DefaultArea;
        skillset = [.. skillset, .. family];
        ShowAchieved = achieved;
        var progress = await db.SkillProgress(catalogue);
        var offered = catalogue.Skillsets.Where(f => RenfoPlanner.Offered(f, progress).Count > 0).ToList();
        var skillsets = offered.Where(f => skillset.Contains(f.Key)).ToList();
        Skillsets = [.. offered.Select(f => new SkillsetChoice(f.Key, f.Skills.Count(s => progress.Achieved.Contains(s.Key)), f.Skills.Count(s => progress.Started.Contains(s.Key)), f.Skills.Count, skillsets.Contains(f)))];
        if (skillsets.Count is 0 or > RenfoPlanner.MaxSkillsets)
        {
            Refused = step is not null;
            return Page();
        }

        Picked = skill;
        Chosen = [.. skillsets.Select(f => new SkillChoices(f.Key, [.. RenfoPlanner.Offered(f, progress)
            .Select(s => new SkillRow(s, progress.StateOf(s), Detail: null, ShowState: true, progress.LevelOf(s)))]))];
        if (step != ProposeStep)
        {
            return Page();
        }

        var chosen = RenfoPlanner.Choose(skill, catalogue, progress);
        if (chosen is null || skillsets.Any(f => chosen.All(s => s.Skillset != f.Key)) || chosen.Any(s => skillsets.All(f => f.Key != s.Skillset)))
        {
            Refused = true;
            return Page();
        }

        if (places.FindArea(Area) is null)
        {
            Refused = true;
            return Page();
        }

        return Redirect("/sessions/plan?" + string.Join('&', chosen.Select(s => $"skill={Uri.EscapeDataString(s.Key)}").Append($"area={Uri.EscapeDataString(Area)}")));
    }
}
