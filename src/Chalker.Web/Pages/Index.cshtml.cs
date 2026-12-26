using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>
/// My dashboard in three sections (ADR 0064): « À faire » (#1004), « Forme » (#1005) and « Progression » (#1006). Above
/// them, the movements I added that the seed has completed since I last looked (#430).
/// </summary>
internal sealed class IndexModel(Clock clock, ChalkerDbContext db, SkillCatalogue catalogue, MovementCatalogue movements, ChalkerSettings settings, TimeProvider time, BenchmarkCatalogue benchmarks) : PageModel
{
    /// <summary>A movement I added that the seed completed and I have not dismissed yet.</summary>
    public sealed record CompletedMovement(Guid Id, string Name);

    public IReadOnlyList<CompletedMovement> Completed { get; private set; } = [];

    public DateTimeOffset Today { get; private set; }

    /// <summary>
    /// The session of today, the first card of « À faire » (#1004, ADR 0064; the rule of #610, #693): the earliest plan of
    /// today, else the latest session done today without a rating, else the latest done today; null when there is none.
    /// </summary>
    public Sessions.IndexModel.Row? Shown { get; private set; }

    public DateOnly Day { get; private set; }

    /// <summary>The sessions to rate (#611): my done sessions of today or yesterday with no rating, newest first; not the one of the first card.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> ToRate { get; private set; } = [];

    /// <summary>The PR offers waiting (ADR 0045); #614 reads the same count.</summary>
    public int Offers { get; private set; }

    /// <summary>My plans of a past day, still to validate, newest first.</summary>
    public IReadOnlyList<Sessions.IndexModel.Row> PastPlans { get; private set; } = [];

    /// <summary>How many cards « À faire » holds: the arrows and the count show from two.</summary>
    public int Cards => (Shown is null ? 0 : 1) + ToRate.Count + PastPlans.Count + (Offers > 0 ? 1 : 0);

    /// <summary>
    /// « Forme » (#1005, ADR 0064 section 3): four tiles, read from the rules that exist and stored nowhere; null before
    /// the first done session, and the section is left out.
    /// </summary>
    public Forme? Forme { get; private set; }

    /// <summary>« Progression » (#1006, ADR 0064 section 4): always shown, each tile with its empty state.</summary>
    public Progression Progression { get; private set; } = null!;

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
        Offers = await Prs.OffersModel.Count(db);
        Forme = await LoadForme(me!.Value);
        Progression = new Progression(
            await LoadForce(plansToday: plan is not null),
            await LoadSkills(me!.Value),
            await Muscles.MuscleReview.Load(db, movements, settings, Day));
    }

    /// <summary>
    /// The tiles of « Forme »: the regularity (#613, ADR 0048), then the queries of the page « Tendances » (#911) worked
    /// out once, there; the nights only with a watch app.
    /// </summary>
    private async Task<Forme?> LoadForme(Guid me)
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
        var regularity = Domain.Regularity.Of(dates, Day, target, first);

        var watch = await db.ConnectedWatch(me) is not null;
        var (load, watched) = await Trends.TrendQueries.Load(db, Day, watch);
        var since = load.Current.Start.AddDays(-7 * Domain.Trends.MeanBlocks);
        var providers = watched.Where(w => w.InLoad && w.Day >= since).Select(w => w.Provider).ToList();
        if (!watch)
        {
            return new Forme(regularity, load, false, null, null, null, providers);
        }

        var nights = await Trends.TrendQueries.NightsSince(db, Day, Day);
        var reading = NightBands.Read(nights, Day);
        var week = Domain.Trends.LastNights(nights, Day);
        return new Forme(regularity, load, true, reading, reading is null ? NightBands.Wait(nights, Day) : null, week,
            [.. providers, .. new[] { reading?.Provider, week?.Provider }.OfType<string>()]);
    }

    /// <summary>
    /// The line « Force » (ADR 0064 section 4): the PR to attempt with the largest expected gain (ADR 0060's rule, in the
    /// order of 0064), else the lift to retest (0048 B7, not offered with a plan today or PR offers waiting, #614), else
    /// the latest PR; null with no record.
    /// </summary>
    private async Task<Progression.Strength?> LoadForce(bool plansToday)
    {
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        if (records.Count == 0)
        {
            return null;
        }

        var attempts = (await Prs.PrAttemptsReader.Load(db, movements, Day)).Lifts;
        var retests = await Prs.RetestCandidates.Load(db, movements, Day);
        if (attempts.Count > 0)
        {
            var best = attempts[0].Best;
            var liftId = attempts[0].LiftId;
            return new Progression.Attempt(await Lift(liftId), best, await Prs.PrAttemptsReader.PlanHolding(db, Day, liftId, attempts[0].Attempts), attempts.Sum(l => l.Attempts.Count) - 1, retests.Count);
        }

        if (!plansToday && Offers == 0 && retests.Count > 0)
        {
            var candidate = retests[0];
            return new Progression.Retest(await Lift(candidate.LiftId), candidate.Reps, candidate.Pr.LoadKg, Prs.RetestCandidates.Months(candidate, Day));
        }

        var latest = records.GroupBy(r => (r.MovementId, r.Reps)).Select(g => PrRules.CurrentPr(g)!)
            .OrderByDescending(r => r.PerformedOn).ThenByDescending(r => r.CreatedAt).First();
        return new Progression.Latest(await Lift(latest.MovementId), latest.Reps, latest.LoadKg);
    }

    private async Task<Progression.Lift> Lift(Guid id)
    {
        var lift = await db.Movements.AsNoTracking().SingleAsync(m => m.Id == id);
        var seeded = lift.IsSeeded ? movements.Find(lift.NameKey) : null;
        return new Progression.Lift(lift.Id, lift.Name, seeded is null ? null : BodyMap.BodyMapMarkup.Slug(seeded.Name));
    }

    /// <summary>The line « Skills »: the achieved count and the next skill in my order of the skillsets (ADR 0064 section 4).</summary>
    private async Task<Progression.SkillLine> LoadSkills(Guid me)
    {
        var progress = await db.SkillProgress(catalogue);
        var athlete = await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == me);
        var next = progress.Next(athlete?.InMyOrder(catalogue.Skillsets) ?? catalogue.Skillsets);
        return new Progression.SkillLine(progress.Achieved.Count, catalogue.All.Count, next, next is null ? null : progress.LevelOf(next));
    }

    /// <summary>« Plus tard » or « Compris » (#1139). No change of the logbook: a copy of it stays up to date.</summary>
    public async Task<IActionResult> OnPostNoticeAsync(SwitchNotice notice)
    {
        var me = db.Athletes.Where(a => a.Id == User.AthleteId());
        var now = time.GetUtcNow();
        switch (notice)
        {
            case SwitchNotice.Invitation:
                // Pressed twice, or on a page left open, it counts once.
                await me.Where(a => a.AppInvitedAt != null && (a.AppLaterAt == null || a.AppLaterAt <= now.AddDays(-Athlete.LaterDays)))
                    .ExecuteUpdateAsync(set => set.SetProperty(a => a.AppLaterAt, now).SetProperty(a => a.AppLaterCount, a => (short)(a.AppLaterCount + 1)));
                break;
            case SwitchNotice.ReadOnlySoon:
                var today = await clock.Today();
                await me.Where(a => a.ReadOnlyFrom > today).ExecuteUpdateAsync(set => set.SetProperty(a => a.ReadOnlySeenOn, today));
                break;
            case SwitchNotice.Undone:
                await me.Where(a => a.SwitchUndoneAt != null).ExecuteUpdateAsync(set => set.SetProperty(a => a.UndoSeenAt, now));
                break;
        }

        return Redirect("/");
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
