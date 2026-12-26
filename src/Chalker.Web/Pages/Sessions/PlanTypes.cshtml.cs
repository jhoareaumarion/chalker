using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The type of each skill of a proposed Renfo (#356, ADR 0035). It saves nothing: its form leads back to the proposal
/// with the types in the address.
/// </summary>
[Changes]
internal sealed class PlanTypesModel(
    ChalkerDbContext db, Clock clock, MovementCatalogue movements, SkillCatalogue skills,
    IStringLocalizer<Resources.Sessions> text) : PageModel
{
    public sealed record Row(Skill Skill, SkillState State, int? Level, RenfoType Type, RenfoType Proposed, bool CanTakeStrength, bool CanTransfer, string Why);

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync([FromQuery(Name = "skill")] List<string> skill, [FromQuery(Name = "type")] Dictionary<string, string>? type)
    {
        var progress = await db.SkillProgress(skills);
        if (RenfoPlanner.Choose(skill, skills, progress) is not { Count: > 0 } chosen)
        {
            return Redirect("/skills/renfo");
        }

        var maxes = await PlanModel.Maxes(db, movements, DateOnly.FromDateTime((await clock.Now()).DateTime));
        var proposed = RenfoPlanner.Types(chosen, progress, movements, maxes);
        var types = RenfoPlanner.Types(chosen, progress, movements, maxes, type);
        Rows = [.. chosen.Select(s =>
        {
            var strong = RenfoPlanner.CanTakeStrength(s, movements, maxes);
            return new Row(s, progress.StateOf(s), progress.LevelOf(s), types[s.Key], proposed[s.Key], strong, RenfoPlanner.CanTransfer(s), Why(s, progress.StateOf(s), proposed[s.Key], strong, maxes));
        })];
        return Page();
    }

    /// <summary>Why this type is proposed, and what strength needs when it cannot be chosen.</summary>
    private string Why(Skill skill, SkillState state, RenfoType proposed, bool strong, Dictionary<string, decimal> maxes)
    {
        if (proposed == RenfoType.Transfer)
        {
            return text["Plan.Types.Why.Transfer"].Value;
        }

        if (!strong)
        {
            // The lifts whose 1RM would let a movement of the skill be loaded heavy.
            var lifts = skill.SupportedBy.Select(s => movements.Find(Movement.KeyOf(s.Movement))!)
                .Where(m => !m.Power && !m.Isolation && !RenfoPlanner.IsHeld(m))
                .Select(m => m.IsLift ? m.Name
                    : RenfoPlanner.BarbellReferences.TryGetValue(m.Name, out var barbell) ? barbell.Lift
                    : RenfoPlanner.BellReferences.TryGetValue(m.Name, out var bell) ? bell.Lift : null)
                .OfType<string>()
                .ToList();
            return lifts.FirstOrDefault(l => !maxes.ContainsKey(Movement.KeyOf(l))) is { } lift
                ? text["Plan.Types.Why.NoMax", lift].Value
                : text["Plan.Types.Why.NothingHeavy"].Value;
        }

        if (proposed == RenfoType.Strength)
        {
            return text[state == SkillState.Available ? "Plan.Types.Why.NotDone" : "Plan.Types.Why.ShortGoal"].Value;
        }

        return state switch
        {
            SkillState.Achieved => text["Plan.Types.Why.Achieved"].Value,
            SkillState.FirstRep or SkillState.InProgress when skill.Full > 5 => text["Plan.Types.Why.LongGoal", skill.Full].Value,
            _ => text["Plan.Types.Why.Endurance"].Value,
        };
    }
}
