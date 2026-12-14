using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// The choices of a planned Renfo (#204): 1 or 2 families, then 1 or 2 skills in each, among those not locked (#297). The achieved
/// ones are shown on request only.
/// Each step is a GET form; a complete choice leads to the proposal.
/// </summary>
internal sealed class RenfoModel(ChalkerDbContext db, SkillCatalogue catalogue) : PageModel
{
    public const string SkillsStep = "skills";

    public const string ProposeStep = "propose";

    /// <summary>A family of step 1.</summary>
    public sealed record FamilyChoice(string Key, int Achieved, int Started, int Total, bool Checked);

    /// <summary>A family of step 2, with the skills it offers.</summary>
    public sealed record SkillChoices(string Family, IReadOnlyList<SkillRow> Skills);

    public IReadOnlyList<FamilyChoice> Families { get; private set; } = [];

    /// <summary>Step 2 when not empty, else step 1.</summary>
    public IReadOnlyList<SkillChoices> Chosen { get; private set; } = [];

    public IReadOnlyList<string> Picked { get; private set; } = [];

    /// <summary>Step 2 also shows the achieved skills.</summary>
    public bool ShowAchieved { get; private set; }

    /// <summary>The choice just submitted breaks a rule.</summary>
    public bool Refused { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "family")] List<string> family, [FromQuery(Name = "skill")] List<string> skill, string? step, bool achieved)
    {
        ShowAchieved = achieved;
        var progress = await db.SkillProgress(catalogue);
        var families = catalogue.Families
            .Where(f => family.Contains(f.Key) && RenfoPlanner.Offered(f, progress).Count > 0)
            .ToList();
        Families = [.. catalogue.Families.Select(f => new FamilyChoice(f.Key, f.Skills.Count(s => progress.Achieved.Contains(s.Key)), f.Skills.Count(s => progress.Started.Contains(s.Key)), f.Skills.Count, families.Contains(f)))];
        if (families.Count is 0 or > RenfoPlanner.MaxFamilies)
        {
            Refused = step is not null;
            return Page();
        }

        Picked = skill;
        Chosen = [.. families.Select(f => new SkillChoices(f.Key, [.. RenfoPlanner.Offered(f, progress)
            .Select(s => new SkillRow(s, progress.StateOf(s), Detail: null, ShowState: true, progress.LevelOf(s)))]))];
        if (step != ProposeStep)
        {
            return Page();
        }

        var chosen = RenfoPlanner.Choose(skill, catalogue, progress);
        if (chosen is null || families.Any(f => chosen.All(s => s.Family != f.Key)) || chosen.Any(s => families.All(f => f.Key != s.Family)))
        {
            Refused = true;
            return Page();
        }

        return Redirect("/sessions/plan?" + string.Join('&', chosen.Select(s => $"skill={Uri.EscapeDataString(s.Key)}")));
    }
}
