using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// My sessions, newest date and time first, then newest created first (#30, #122), so that plans of later dates sit above today.
/// <c>?shown=n</c> shows the first n, a multiple of 20, so "the next 20" adds to the list rather than replacing it;
/// the page always reaches the first 20 of today and before. (<c>page</c> is a route value in Razor Pages.) Each card
/// leads to its page (#558); editing one has its own page. The calendar above the list (#211) shows the week of
/// <c>?at=date</c>, today by default, or its month with <c>?cal=month</c>. Only the athlete's own sessions are read
/// (ADR 0005).
/// </summary>
internal sealed class IndexModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, BenchmarkCatalogue benchmarks, ChalkerSettings settings, PolarCheck check, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Sessions> text) : PageModel
{
    public const int PageSize = 20;

    public sealed record Row(Guid Id, DateOnly PerformedOn, TimeOnly PerformedAt, string? Notes, IReadOnlyList<SessionPart> Parts, MuscleLevels? Muscles, IReadOnlyDictionary<Guid, LiftMaxView> Maxes, bool Planned, IReadOnlyList<string> PlannedSkills, IReadOnlyList<string> PlannedLifts, short? Rpe, string Version, string? AreaKey = null, IReadOnlySet<Guid>? PrSets = null, IReadOnlyDictionary<Guid, IReadOnlyList<PrescriptionDifference>>? Differences = null, int? DurationSeconds = null, DurationSource? DurationSource = null, Workout? Watch = null)
    {
        /// <summary>What a part changes against its benchmark version, null for a part that is not an attempt of a known benchmark (#616).</summary>
        public IReadOnlyList<PrescriptionDifference>? DifferencesOf(SessionPart part) => Differences?.GetValueOrDefault(part.Id);

        /// <summary>Whether an attempt of a benchmark in this session is modified: the card and the page carry the mark (#616).</summary>
        public bool IsModified => Differences?.Values.Any(d => d.Count > 0) == true;

        /// <summary>A session just done and not rated yet asks for its rating (#391).</summary>
        public bool AsksRating(DateOnly today) => !Planned && Rpe is null && PerformedOn <= today && PerformedOn >= today.AddDays(-1);

        /// <summary>The duration that counts (#901, ADR 0061): typed, then the linked workout's, then the run's.</summary>
        public CountedDuration? Duration => SessionLoad.Counted(DurationSeconds, DurationSource, Watch?.DurationSeconds);

        /// <summary>The load of the session, its rating times its duration (#899, ADR 0061); null without one of the two.</summary>
        public int? Load => SessionLoad.Of(Rpe, Duration?.Seconds);

        /// <summary>A plan whose day has come is to be validated (#204).</summary>
        public bool IsDue(DateOnly today) => Planned && PerformedOn <= today;

        /// <summary>A plan whose day has come can be run, a WOD included (ADR 0049).</summary>
        public bool Runs(DateOnly today) => IsDue(today);
    }

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    /// <summary>The watch's workout proposed to a done session of the list, by session (#902); none without a watch app connected.</summary>
    public IReadOnlyDictionary<Guid, WorkoutView> Proposals { get; private set; } = new Dictionary<Guid, WorkoutView>();

    /// <summary>One PR a save has just recorded (#545): the gain is null for the first record of a lift and rep count.</summary>
    /// <param name="Ratio">The load to the athlete's weight on its day (#890, ADR 0059), when it shows.</param>
    public sealed record Recorded(string Lift, int Reps, decimal LoadKg, decimal? Gain, decimal? Ratio = null);

    /// <summary>The PRs the last save recorded, told once on the page it lands on.</summary>
    public IReadOnlyList<Recorded> PrsRecorded { get; private set; } = [];

    /// <summary>The lifts a WOD set of the session just saved raised a PR to attempt for, told once (#875).</summary>
    public IReadOnlyList<Prs.PrTryLine> PrsToTry { get; private set; } = [];

    /// <summary>The session's page, which is where saving, rating and finishing a run lead (#558).</summary>
    public static string PageUrl(Guid id) => $"/sessions/{id}";

    public DateOnly Today { get; private set; }

    /// <summary>How many rows this page may show: a multiple of <see cref="PageSize"/>.</summary>
    public int Shown { get; private set; }

    public bool HasMore { get; private set; }

    public SessionCalendar Calendar { get; private set; } = null!;

    /// <summary>Every session of the athlete, in the order of the list, to the day it is on.</summary>
    private Dictionary<Guid, int> _positions = [];

    public async Task OnGetAsync(int shown = PageSize, string? cal = null, DateOnly? at = null)
    {
        Today = await clock.Today();
        PrsRecorded = await LoadRecorded(db, TempData, HttpContext);
        PrsToTry = await LoadToTry(db, catalogue, TempData, Today);
        var all = await db.Sessions.AsNoTracking()
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Select(s => new CalendarSession(
                s.Id,
                s.PerformedOn,
                s.IsPlanned,
                s.Parts.Any(p => p is AmrapPart || p is ForTimePart || p is EmomPart),
                s.Parts.Any(p => p is StrengthPart),
                s.Parts.Any(p => p is AccessoryPart)))
            .ToListAsync();
        _positions = all.Select((s, i) => (s.Id, i)).ToDictionary();
        Calendar = SessionCalendar.Build(all, Today, at ?? Today, cal == "month");

        // The list opens at today (#211): the plans of later dates come first, so the page reaches past them.
        var later = all.Count(s => s.PerformedOn > Today);
        Shown = Math.Max(Math.Clamp(shown / PageSize, 1, 1000) * PageSize, Pages(later + 1));
        await List();
    }

    /// <summary>The PRs the last save recorded, told once: on the page the save lands on, a session's page or the list.</summary>
    internal static async Task<IReadOnlyList<Recorded>> LoadRecorded(ChalkerDbContext db, Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionary tempData, HttpContext http)
    {
        var ids = PrRecorder.Told(tempData);
        var queued = PrRecorder.ToldQueued(tempData);
        if (ids.Count == 0)
        {
            return [];
        }

        var weights = queued ? null : await Prs.WeightBeside.Load(db, http);

        var recorded = await db.RepMaxRecords.AsNoTracking().Where(r => ids.Contains(r.Id)).ToListAsync();
        var liftIds = recorded.Select(r => r.MovementId).Distinct().ToList();
        var names = await db.Movements.AsNoTracking().Where(m => liftIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name);
        var all = await db.RepMaxRecords.AsNoTracking().Where(r => liftIds.Contains(r.MovementId)).ToListAsync();
        return [.. recorded.OrderBy(r => names[r.MovementId], StringComparer.CurrentCulture).ThenBy(r => r.Reps).Select(r =>
            new Recorded(names[r.MovementId], r.Reps, r.LoadKg, PrRules.PrsAtTheirDate(all.Where(x => x.MovementId == r.MovementId && x.Reps == r.Reps)).GetValueOrDefault(r.Id), weights?.RatioOf(r)))];
    }

    /// <summary>
    /// The lifts whose PR to attempt a WOD set of the session just saved raised (#875, ADR 0060), with those rep counts:
    /// the estimate is the highest of the lift and its set is the session's, or the session would not be its source.
    /// </summary>
    internal static async Task<IReadOnlyList<Prs.PrTryLine>> LoadToTry(ChalkerDbContext db, MovementCatalogue catalogue, Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionary tempData, DateOnly today)
    {
        if (PrRecorder.ToTry(tempData) is not { } sessionId)
        {
            return [];
        }

        var read = await Prs.PrAttemptsReader.Load(db, catalogue, today);
        var raised = read.Lifts
            .Select(l => new LiftPrsToAttempt(l.LiftId, [.. l.Attempts.Where(a => a.Source.SessionId == sessionId && a.Source.Part is PrSourcePart.Amrap or PrSourcePart.ForTime or PrSourcePart.Emom)]))
            .Where(l => l.Attempts.Count > 0);
        return await Prs.PrTryLine.Of(db, catalogue, raised);
    }

    /// <summary>The list at a session's card, long enough to hold it.</summary>
    public string CardLink(Guid id) => CardAddress(Math.Max(Shown, Pages(_positions[id] + 1)), id);

    /// <summary>
    /// The list at a session's card from another page, showing enough rows to hold it: the sessions of later dates
    /// and those of its date from its time come first.
    /// </summary>
    public static async Task<string> CardUrl(ChalkerDbContext db, Session session)
    {
        var (date, time, created) = (session.PerformedOn, session.PerformedAt, session.CreatedAt);
        var before = await db.Sessions.CountAsync(s => s.PerformedOn > date
            || (s.PerformedOn == date && (s.PerformedAt > time || (s.PerformedAt == time && s.CreatedAt > created))));
        return CardAddress(Pages(before + 1), session.Id);
    }

    /// <summary>The number of rows of the pages that hold <paramref name="rows"/> rows.</summary>
    internal static int Pages(int rows) => (((rows - 1) / PageSize) + 1) * PageSize;

    private static string CardAddress(int shown, Guid id) => shown > PageSize ? $"/sessions?shown={shown}#session-{id}" : $"/sessions#session-{id}";

    private async Task List()
    {
        var sessions = await WithParts(db.Sessions.AsNoTracking()
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Take(Shown + 1)).ToListAsync();
        HasMore = sessions.Count > Shown;
        Rows = await Of(db, catalogue, benchmarks, settings, User.AthleteId()!.Value, sessions.Take(Shown).ToList());
        Proposals = await ProposalsFor(db, clock, text, check, User.AthleteId()!.Value, Rows);
    }

    /// <summary>
    /// The watch's workouts proposed to the done sessions among <paramref name="rows"/>, by session (#902, ADR 0061
    /// section 4), as their cards show them; none without a watch app connected.
    /// </summary>
    /// <remarks>
    /// A card of a done session with nothing linked nor proposed, whose workout may not have arrived yet, starts a check
    /// of Polar at once (#903), for the next view: this one is not slowed.
    /// </remarks>
    internal static async Task<IReadOnlyDictionary<Guid, WorkoutView>> ProposalsFor(ChalkerDbContext db, Clock clock, Microsoft.Extensions.Localization.IStringLocalizer text, PolarCheck check, Guid athleteId, IReadOnlyCollection<Row> rows)
    {
        var done = rows.Where(r => !r.Planned).ToList();
        if (done.Count == 0 || await db.ConnectedWatch(athleteId) is null)
        {
            return new Dictionary<Guid, WorkoutView>();
        }

        var zone = await clock.Zone();
        var proposed = await db.ProposedWorkouts(done.Min(r => r.PerformedOn), done.Max(r => r.PerformedOn), zone);
        var today = await clock.Today();
        if (done.Any(r => !proposed.ContainsKey(r.Id) && MayAwaitWorkout(r, today)))
        {
            check.Open(athleteId);
        }

        return done.Where(r => proposed.ContainsKey(r.Id)).ToDictionary(r => r.Id, r => WorkoutView.Of(proposed[r.Id], zone, text));
    }

    /// <summary>
    /// A done session with nothing linked, of the days Polar still gives (#903): its workout may arrive. A session at
    /// 00:00 is never proposed one.
    /// </summary>
    internal static bool MayAwaitWorkout(Row row, DateOnly today) =>
        !row.Planned && row.Watch is null && row.PerformedAt != TimeOnly.MinValue && row.PerformedOn >= today.AddDays(-WorkoutQueries.ListDays);

    /// <summary>The sessions with what a card or a page shows of them.</summary>
    internal static IQueryable<Session> WithParts(IQueryable<Session> sessions) => sessions
        .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery();

    /// <summary>The rows of sessions loaded with <see cref="WithParts"/>: the list shows them as cards, the session's page as a whole.</summary>
    internal static async Task<IReadOnlyList<Row>> Of(ChalkerDbContext db, MovementCatalogue catalogue, BenchmarkCatalogue benchmarks, ChalkerSettings settings, Guid athleteId, IReadOnlyList<Session> sessions)
    {
        // The athlete's current « Homme » / « Femme » choice: loads are compared with it on each view (#616, #624).
        var loads = sessions.Any(s => s.Parts.Any(p => p.BenchmarkKey is not null))
            ? await db.Athletes.AsNoTracking().Where(a => a.Id == athleteId).Select(a => a.Sex).SingleOrDefaultAsync()
            : null;
        var map = await SessionMap.Load(db, catalogue, settings.WarmupEnabled);
        var maxes = await SessionMaxes.Load(db, catalogue);
        // The names of the lifts a Renfo was planned for (ADR 0046), read once for the page.
        var lifts = sessions.Any(s => s.PlannedLifts.Length > 0)
            ? await db.Movements.AsNoTracking().Where(m => m.IsLift).ToDictionaryAsync(m => m.Id, m => m.Name)
            : [];
        // The workout linked to each done session (#901): its block, and its duration in the load.
        var done = sessions.Where(s => !s.IsPlanned).Select(s => s.Id).ToList();
        IReadOnlyDictionary<Guid, Workout> watches = done.Count > 0 ? await db.LinkedWorkouts(done) : new Dictionary<Guid, Workout>();
        return [.. sessions.Select(s =>
        {
            var parts = s.Parts.OrderBy(p => p.Position).ToList();
            // A plan has worked no muscle yet.
            return new Row(s.Id, s.PerformedOn, s.PerformedAt, s.Notes, parts, s.IsPlanned ? null : map.Of(parts, s.PerformedOn), maxes.Of(parts, s.PerformedOn), s.IsPlanned, s.PlannedSkills, [.. s.PlannedLifts.Where(lifts.ContainsKey).Select(id => lifts[id])], s.Rpe, EntryVersion.Of(s.UpdatedAt), s.AreaKey, s.IsPlanned ? null : maxes.PrSets(s), s.IsPlanned ? [] : Modifications(benchmarks, parts, loads), s.DurationSeconds, s.DurationSource, watches.GetValueOrDefault(s.Id));
        })];
    }

    /// <summary>The differences of each part that is an attempt of a benchmark of the catalogue, empty for one done as prescribed.</summary>
    private static Dictionary<Guid, IReadOnlyList<PrescriptionDifference>> Modifications(BenchmarkCatalogue benchmarks, IEnumerable<SessionPart> parts, Sex? loads) =>
        parts.Where(p => benchmarks.Find(p.BenchmarkKey) is { } b && p.BenchmarkVersion is not null && b.Fits(p))
            .ToDictionary(p => p.Id, p => BenchmarkPrescription.Differences(p, benchmarks.Find(p.BenchmarkKey)!.Version(p.BenchmarkVersion!.Value), loads));
}
