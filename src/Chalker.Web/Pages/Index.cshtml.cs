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

    /// <summary>En attente (#611): my done sessions of today or yesterday with no rating, newest first, as list cards.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> ToRate { get; private set; } = [];

    /// <summary>The PR offers waiting (ADR 0045); #614 reads the same count.</summary>
    public int Offers { get; private set; }

    /// <summary>My plans of a past day, still to validate, newest first.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> PastPlans { get; private set; } = [];

    /// <summary>Whether the server has something waiting; the outbox line is the script's (it is on the phone).</summary>
    public bool HasPending => ToRate.Count > 0 || Offers > 0 || PastPlans.Count > 0;

    public bool PlansAreToday { get; private set; }

    /// <summary>A recent PR of the Mes PR block (#612): <see cref="Gain"/> is null for a first PR.</summary>
    public sealed record RecentPr(Guid LiftId, string Lift, string? PictogramSlug, int Reps, decimal LoadKg, DateOnly PerformedOn, decimal? Gain);

    /// <summary>The most recent PRs in the last <see cref="PrDays"/> days, newest first (ADR 0048); derived from the records, never stored.</summary>
    public IReadOnlyList<RecentPr> RecentPrs { get; private set; } = [];

    /// <summary>A lift to retest (#614, ADR 0048): its PR and the age of it in months.</summary>
    public sealed record Retest(Guid LiftId, string Lift, int Reps, decimal LoadKg, int Months);

    /// <summary>The question at the top of Mes PR; null when there is no candidate, a plan today or PR offers waiting.</summary>
    public Retest? RetestQuestion { get; private set; }

    private const int PrDays = 90;

    private const int PrCount = 3;

    /// <summary>Régularité (#613, ADR 0048); null before the first done session.</summary>
    public Regularity? Regularity { get; private set; }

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

        var toRate = await Sessions.IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.Rpe == null && s.PerformedOn <= Day && s.PerformedOn >= Day.AddDays(-1)))
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).ToListAsync();
        var past = await Sessions.IndexModel.WithParts(plans.Where(s => s.PerformedOn < Day))
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).ToListAsync();
        var rows = await Sessions.IndexModel.Of(db, movements, benchmarks, settings, me!.Value, [.. today, .. toRate, .. past]);
        Plans = [.. rows.Take(today.Count)];
        ToRate = [.. rows.Skip(today.Count).Take(toRate.Count)];
        PastPlans = [.. rows.Skip(today.Count + toRate.Count)];
        Offers = await Prs.OffersModel.Count(db);
        RecentPrs = await LoadRecentPrs();
        RetestQuestion = PlansAreToday || Offers > 0 ? null : await LoadRetest();
        Regularity = await LoadRegularity(me);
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

    /// <summary>
    /// Done sessions by their own date, which is a local date and is not converted: only the dates of the window are read,
    /// and the first done session's date, which starts the window (#613).
    /// </summary>
    private async Task<Regularity?> LoadRegularity(Guid? me)
    {
        var done = db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn <= Day);
        var first = await done.MinAsync(s => (DateOnly?)s.PerformedOn);
        if (first is null)
        {
            return null;
        }

        var from = Domain.Regularity.MondayOf(Day).AddDays(-7 * Domain.Regularity.WindowWeeks);
        var dates = await done.Where(s => s.PerformedOn >= from).Select(s => s.PerformedOn).ToListAsync();
        var target = await db.Athletes.AsNoTracking().Where(a => a.Id == me).Select(a => a.WeeklyTarget).SingleOrDefaultAsync();
        return Domain.Regularity.Of(dates, Day, target, first);
    }

    /// <summary>
    /// The records that were a PR at their date and are at most 90 days old (ADR 0048). A first record of a lift and rep
    /// count counts only when it comes from a session: typed maxes would fill the block with "first PRs".
    /// </summary>
    private async Task<IReadOnlyList<RecentPr>> LoadRecentPrs()
    {
        var since = Day.AddDays(-PrDays);
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        var recent = records.GroupBy(r => (r.MovementId, r.Reps))
            .SelectMany(g => PrRules.PrsAtTheirDate(g).Select(pr => (Record: g.Single(r => r.Id == pr.Key), Gain: pr.Value)))
            .Where(x => x.Record.PerformedOn >= since && (x.Gain is not null || x.Record.SessionId is not null))
            .OrderByDescending(x => x.Record.PerformedOn).ThenByDescending(x => x.Record.CreatedAt)
            .Take(PrCount)
            .ToList();
        var ids = recent.Select(x => x.Record.MovementId).Distinct().ToList();
        var lifts = await db.Movements.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        return [.. recent.Select(x =>
        {
            var lift = lifts[x.Record.MovementId];
            var seeded = lift.IsSeeded ? movements.Find(lift.NameKey) : null;
            return new RecentPr(lift.Id, lift.Name, seeded is null ? null : BodyMap.BodyMapMarkup.Slug(seeded.Name), x.Record.Reps, x.Record.LoadKg, x.Record.PerformedOn, x.Gain);
        })];
    }

    /// <summary>
    /// The first lift to retest (#614, ADR 0048): only the lifts the PR session picker shows, and a drop lift at 1 only. The
    /// trainings are the done sessions since the oldest PR: a Force set that is not a warm-up, or a Renfo planned for the lift.
    /// </summary>
    private async Task<Retest?> LoadRetest()
    {
        var lifts = (await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync()).Where(m => m.IsSeeded)
            .Select(m => (Lift: m, Seed: movements.Find(m.NameKey)))
            .Where(l => l.Seed is { IsLift: true })
            .ToDictionary(l => l.Lift.Id, l => l);
        var records = (await db.RepMaxRecords.AsNoTracking().ToListAsync()).Where(r => lifts.TryGetValue(r.MovementId, out var l) && (!l.Seed!.Drop || r.Reps == 1)).ToList();
        var since = records.Select(r => r.PerformedOn).DefaultIfEmpty(Day).Min();
        if (since > Day.AddDays(-PrRetests.MinAgeDays))
        {
            return null;
        }

        var done = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn > since && s.PerformedOn <= Day)
            .Select(s => new { s.Id, s.PerformedOn, s.PlannedLifts, Force = s.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Where(x => !x.IsWarmup).Select(x => x.MovementId).Distinct().ToList() })
            .ToListAsync();
        var trained = done.SelectMany(s => s.Force.Select(l => new PrRetests.Training(s.Id, s.PerformedOn, l, false))
            .Concat(s.PlannedLifts.Select(l => new PrRetests.Training(s.Id, s.PerformedOn, l, true))));
        var candidates = PrRetests.Of(records, trained, Day);
        if (candidates.Count == 0)
        {
            return null;
        }

        var candidate = candidates[0];

        var months = (int)Math.Round((Day.DayNumber - candidate.Pr.PerformedOn.DayNumber) / 30.44);
        return new Retest(candidate.LiftId, lifts[candidate.LiftId].Lift.Name, candidate.Reps, candidate.Pr.LoadKg, months);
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
