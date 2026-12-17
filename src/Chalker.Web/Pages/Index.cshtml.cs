using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>
/// My dashboard. Its Skills section has one tile per skillset: my level there and what to work on (#176). Under it, the
/// tile of the muscle review (#386): the muscles to strengthen first (#388). Above them, the movements I added that the
/// seed has completed since I last looked (#430).
/// </summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, MovementCatalogue movements, ChalkerSettings settings, TimeProvider time, BenchmarkCatalogue benchmarks) : PageModel
{
    /// <summary>A movement I added that the seed completed and I have not dismissed yet.</summary>
    public sealed record CompletedMovement(Guid Id, string Name);

    public IReadOnlyList<CompletedMovement> Completed { get; private set; } = [];

    /// <summary>A skillset on the home page: its progress, my level in it and what to work on.</summary>
    public sealed record SkillsetTile(string Key, int Achieved, int Total, int Started, IReadOnlyList<Skill> Level, IReadOnlyList<ToDoSkill> ToDo);

    /// <summary>A skill to work on, with my best set when started.</summary>
    public sealed record ToDoSkill(Skill Skill, int? Best);

    public DateTimeOffset Today { get; private set; }

    public int Achieved { get; private set; }

    public int Total => catalogue.All.Count;

    /// <summary>My plans dated today in time order, else the next plan to come (#610); the cards are those of the sessions list.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> Plans { get; private set; } = [];

    public DateOnly Day { get; private set; }

    public bool PlansAreToday { get; private set; }

    public IReadOnlyList<SkillsetTile> Skillsets { get; private set; } = [];

    /// <summary>The review the tile is drawn from; no priority without a done session.</summary>
    public Muscles.MuscleReview Review { get; private set; } = null!;

    public async Task OnGetAsync()
    {
        Today = await clock.Now();
        // The catalogue is shared: the author is filtered here. Only the author is told (#430, an exception to #27).
        var me = User.AthleteId();
        Completed = await db.Movements.AsNoTracking()
            .Where(m => m.CreatedByAthleteId == me && m.CompletedAt != null && m.CompletionSeenAt == null)
            .OrderBy(m => m.NameKey)
            .Select(m => new CompletedMovement(m.Id, m.Name))
            .ToListAsync();
        Day = await clock.Today();
        var plans = db.Sessions.AsNoTracking().Where(s => s.IsPlanned);
        var today = await Sessions.IndexModel.WithParts(plans.Where(s => s.PerformedOn == Day)).OrderBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).ThenBy(s => s.Id).ToListAsync();
        PlansAreToday = today.Count > 0;
        if (!PlansAreToday)
        {
            today = await Sessions.IndexModel.WithParts(plans.Where(s => s.PerformedOn > Day)).OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).ThenBy(s => s.Id).Take(1).ToListAsync();
        }

        Plans = await Sessions.IndexModel.Of(db, movements, benchmarks, settings, me!.Value, today);
        Review = await Muscles.MuscleReview.Load(db, movements, settings, DateOnly.FromDateTime(Today.DateTime));

        var progress = await db.SkillProgress(catalogue);
        var level = catalogue.Level(progress.Achieved).ToList();

        var id = User.AthleteId();
        var athlete = await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);

        Achieved = progress.Achieved.Count;
        Skillsets =
        [
            .. (athlete?.InMyOrder(catalogue.Skillsets) ?? catalogue.Skillsets).Select(f => new SkillsetTile(
                f.Key,
                f.Skills.Count(s => progress.Achieved.Contains(s.Key)),
                f.Skills.Count,
                f.Skills.Count(s => progress.Started.Contains(s.Key)),
                [.. level.Where(s => s.Skillset == f.Key)],
                // Started skills first, then the available ones, both in tree order.
                [.. f.Skills.Where(s => progress.Started.Contains(s.Key)).Concat(f.Skills.Where(s => progress.StateOf(s) == SkillState.Available))
                    .Select(s => new ToDoSkill(s, progress.LevelOf(s)))])),
        ];
    }

    /// <summary>Dismisses the message for the movements shown: only mine, only completed ones.</summary>
    public async Task<IActionResult> OnPostSeenAsync(Guid[] ids)
    {
        var me = User.AthleteId();
        await db.Movements
            .Where(m => ids.Contains(m.Id) && m.CreatedByAthleteId == me && m.CompletedAt != null && m.CompletionSeenAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.CompletionSeenAt, time.GetUtcNow()));
        return Redirect("/");
    }
}
