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
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, MovementCatalogue movements, ChalkerSettings settings, TimeProvider time, BenchmarkCatalogue benchmarks, WatchCheck check, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Sessions> sessionsText) : PageModel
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

    /// <summary>
    /// The one session of Aujourd'hui (#610, #693), as the card of the sessions list: the earliest plan of today, else the
    /// latest session done today without a rating, else the latest done today; null when there is none.
    /// </summary>
    public Sessions.IndexModel.Row? Shown { get; private set; }

    public DateOnly Day { get; private set; }

    /// <summary>The watch's workout proposed to the done sessions of the cards, by session (#902).</summary>
    public IReadOnlyDictionary<Guid, Sessions.WorkoutView> Proposals { get; private set; } = new Dictionary<Guid, Sessions.WorkoutView>();

    /// <summary>En attente (#611): my done sessions of today or yesterday with no rating, newest first, as list cards; not the one shown in Aujourd'hui.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> ToRate { get; private set; } = [];

    /// <summary>The PR offers waiting (ADR 0045); #614 reads the same count.</summary>
    public int Offers { get; private set; }

    /// <summary>My plans of a past day, still to validate, newest first.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> PastPlans { get; private set; } = [];

    /// <summary>Whether the server has something waiting; the outbox line is the script's (it is on the phone).</summary>
    public bool HasPending => ToRate.Count > 0 || Offers > 0 || PastPlans.Count > 0;

    /// <summary>Whether I have a plan today, shown or not: a lift is not offered for a retest then (#614).</summary>
    public bool PlansAreToday { get; private set; }

    /// <summary>A recent PR of the Mes PR block (#612): <see cref="Gain"/> is null for a first PR.</summary>
    public sealed record RecentPr(Guid LiftId, string Lift, string? PictogramSlug, int Reps, decimal LoadKg, DateOnly PerformedOn, decimal? Gain);

    /// <summary>The most recent PRs in the last <see cref="PrDays"/> days, newest first (ADR 0048); derived from the records, never stored.</summary>
    public IReadOnlyList<RecentPr> RecentPrs { get; private set; } = [];

    /// <summary>A lift to retest (#614, ADR 0048): its PR and the age of it in months.</summary>
    public sealed record Retest(Guid LiftId, string Lift, int Reps, decimal LoadKg, int Months);

    /// <summary>The question at the top of Mes PR; null when there is no candidate, a plan today or PR offers waiting.</summary>
    public Retest? RetestQuestion { get; private set; }

    /// <summary>
    /// « PR à tenter » (#875, ADR 0060): the lifts with a PR to attempt, the lift with the newest set first, at most
    /// <see cref="PrsToAttempt.HomeLines"/>; empty with none, and the block is left out.
    /// </summary>
    public IReadOnlyList<Prs.PrTryLine> PrsToTry { get; private set; } = [];

    /// <summary>How many lifts have a PR to attempt in all: « Voir les N » when it is more than the lines shown.</summary>
    public int PrsToTryTotal { get; private set; }

    /// <summary>For a lift of the block, the earliest plan of today or later that holds a Force set of it at a rep count to attempt.</summary>
    public IReadOnlyDictionary<Guid, (Guid SessionId, DateOnly On)> Planned { get; private set; } = new Dictionary<Guid, (Guid, DateOnly)>();

    private const int PrDays = 90;

    private const int PrCount = 3;

    /// <summary>Régularité (#613, ADR 0048); null before the first done session.</summary>
    public Regularity? Regularity { get; private set; }

    /// <summary>Tendances (#912, ADR 0061 section 6): this week's load and its gap to the mean of the 4 weeks before; null without a value.</summary>
    public (int Load, double Gap)? TrendLoad { get; private set; }

    /// <summary>Tendances: the gap of the 7-night RMSSD to the 4 weeks before; null without a watch app or before the bands are active.</summary>
    public double? TrendRmssd { get; private set; }

    /// <summary>The watches the lines of « Tendances » come from (ADR 0062 section 6).</summary>
    public IReadOnlyList<string> TrendProviders { get; private set; } = [];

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
        var plan = await Sessions.IndexModel.WithParts(plans.Where(s => s.PerformedOn == Day)).OrderBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).ThenBy(s => s.Id).FirstOrDefaultAsync();
        PlansAreToday = plan is not null;

        var toRate = await Sessions.IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.Rpe == null && s.PerformedOn <= Day && s.PerformedOn >= Day.AddDays(-1)))
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).ToListAsync();
        // The latest done today without a rating comes first in toRate; failing that, the latest done today, rated.
        var shown = plan ?? toRate.FirstOrDefault(s => s.PerformedOn == Day)
            ?? await Sessions.IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.PerformedOn == Day))
                .OrderByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).FirstOrDefaultAsync();
        toRate = [.. toRate.Where(s => s.Id != shown?.Id)];
        var past = await Sessions.IndexModel.WithParts(plans.Where(s => s.PerformedOn < Day))
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).ToListAsync();
        var first = shown is null ? 0 : 1;
        var rows = await Sessions.IndexModel.Of(db, movements, benchmarks, settings, me!.Value, [.. shown is null ? [] : new[] { shown }, .. toRate, .. past]);
        Shown = rows.Take(first).SingleOrDefault();
        ToRate = [.. rows.Skip(first).Take(toRate.Count)];
        PastPlans = [.. rows.Skip(first + toRate.Count)];
        Proposals = await Sessions.IndexModel.ProposalsFor(db, clock, sessionsText, check, me!.Value, [.. rows.Take(first + toRate.Count)]);
        Offers = await Prs.OffersModel.Count(db);
        RecentPrs = await LoadRecentPrs();
        await LoadPrsToTry();
        // « PR à tenter » answers the same question as the retest one: while it shows, the question does not (ADR 0060).
        RetestQuestion = PlansAreToday || Offers > 0 || PrsToTryTotal > 0 ? null : await LoadRetest();
        Regularity = await LoadRegularity(me);
        await LoadTrends(me!.Value);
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
    private async Task LoadTrends(Guid me)
    {
        // The queries of the page « Tendances » (#911): worked out once, there.
        var watch = await db.ConnectedWatch(me) is not null;
        var load = await Trends.TrendQueries.Load(db, Day, watch);
        var trend = load.Trend;
        TrendLoad = trend.Current.Load > 0 && trend.Gap is { } gap ? (trend.Current.Load, gap) : null;
        var night = watch ? await Trends.TrendQueries.Tonight(db, Day) : null;
        TrendRmssd = night?.Rmssd.Gap;
        // The gap of the load reads the blocks of its mean too.
        var since = trend.Current.Start.AddDays(-7 * Domain.Trends.MeanBlocks);
        TrendProviders = [.. load.Watched.Where(w => TrendLoad is not null && w.InLoad && w.Day >= since).Select(w => w.Provider)
            .Concat(night is null ? [] : [night.Provider]).Distinct()];
    }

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

    private async Task LoadPrsToTry()
    {
        var read = await Prs.PrAttemptsReader.Load(db, movements, Day);
        PrsToTryTotal = read.Lifts.Count;
        var shown = read.Lifts.Take(PrsToAttempt.HomeLines).ToList();
        PrsToTry = await Prs.PrTryLine.Of(db, movements, shown);
        if (shown.Count == 0)
        {
            return;
        }

        var ids = shown.Select(l => l.LiftId).ToList();
        var plans = await db.Sessions.AsNoTracking().Where(s => s.IsPlanned && s.PerformedOn >= Day)
            .Where(s => s.Parts.OfType<StrengthPart>().Any(p => p.Sets.Any(x => !x.IsWarmup && ids.Contains(x.MovementId))))
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).ThenBy(s => s.Id).ToListAsync();
        var planned = new Dictionary<Guid, (Guid, DateOnly)>();
        foreach (var lift in shown)
        {
            var reps = lift.Attempts.Select(a => (int)a.Reps).ToHashSet();
            var plan = plans.FirstOrDefault(s => s.Parts.OfType<StrengthPart>().Any(p => p.Sets.Any(x => !x.IsWarmup && x.MovementId == lift.LiftId && reps.Contains(x.Reps))));
            if (plan is not null)
            {
                planned[lift.LiftId] = (plan.Id, plan.PerformedOn);
            }
        }

        Planned = planned;
    }

    /// <summary>
    /// « Ignorer » on a line of « PR à tenter » (#875): hides the whole lift, one row per rep count, each until a set
    /// gives a higher estimate there. Back to the home page; a lift with nothing to attempt stores nothing.
    /// </summary>
    public async Task<IActionResult> OnPostIgnoreTryAsync(Guid id)
    {
        var read = await Prs.PrAttemptsReader.Load(db, movements, await clock.Today(), id);
        var now = time.GetUtcNow();
        var stored = await db.PrAttemptDismissals.Where(d => d.MovementId == id).ToListAsync();
        foreach (var attempt in read.Lifts.SelectMany(l => l.Attempts))
        {
            if (stored.FirstOrDefault(d => d.Reps == attempt.Reps) is { } row)
            {
                row.Ignore(attempt.EstimateKg, now);
            }
            else
            {
                db.PrAttemptDismissals.Add(new PrAttemptDismissal(id, attempt.Reps, attempt.EstimateKg, now));
            }
        }

        await db.SaveChangesAsync();
        return Redirect("/");
    }

    /// <summary>
    /// The first lift to retest (#614, ADR 0048), among the candidates the PR session picker marks too (#623).
    /// </summary>
    private async Task<Retest?> LoadRetest()
    {
        var candidates = await Prs.RetestCandidates.Load(db, movements, Day);
        if (candidates.Count == 0)
        {
            return null;
        }

        var candidate = candidates[0];
        var lift = await db.Movements.AsNoTracking().SingleAsync(m => m.Id == candidate.LiftId);
        return new Retest(candidate.LiftId, lift.Name, candidate.Reps, candidate.Pr.LoadKg, Prs.RetestCandidates.Months(candidate, Day));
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
