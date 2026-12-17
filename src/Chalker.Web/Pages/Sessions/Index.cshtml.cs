using Chalker.Domain;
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
internal sealed class IndexModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, ChalkerSettings settings) : PageModel
{
    public const int PageSize = 20;

    public sealed record Row(Guid Id, DateOnly PerformedOn, TimeOnly PerformedAt, string? Notes, IReadOnlyList<SessionPart> Parts, MuscleLevels? Muscles, IReadOnlyDictionary<Guid, LiftMaxView> Maxes, bool Planned, IReadOnlyList<string> PlannedSkills, IReadOnlyList<string> PlannedLifts, short? Rpe, string Version, string? AreaKey = null, IReadOnlySet<Guid>? PrSets = null)
    {
        /// <summary>A session just done and not rated yet asks for its rating (#391).</summary>
        public bool AsksRating(DateOnly today) => !Planned && Rpe is null && PerformedOn <= today && PerformedOn >= today.AddDays(-1);

        /// <summary>A plan whose day has come is to be validated (#204).</summary>
        public bool IsDue(DateOnly today) => Planned && PerformedOn <= today;
    }

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    /// <summary>One PR a save has just recorded (#545): the gain is null for the first record of a lift and rep count.</summary>
    public sealed record Recorded(string Lift, int Reps, decimal LoadKg, decimal? Gain);

    /// <summary>The PRs the last save recorded, told once on the page it lands on.</summary>
    public IReadOnlyList<Recorded> PrsRecorded { get; private set; } = [];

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
        PrsRecorded = await LoadRecorded(db, TempData);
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
    internal static async Task<IReadOnlyList<Recorded>> LoadRecorded(ChalkerDbContext db, Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionary tempData)
    {
        var ids = PrRecorder.Told(tempData);
        if (ids.Count == 0)
        {
            return [];
        }

        var recorded = await db.RepMaxRecords.AsNoTracking().Where(r => ids.Contains(r.Id)).ToListAsync();
        var liftIds = recorded.Select(r => r.MovementId).Distinct().ToList();
        var names = await db.Movements.AsNoTracking().Where(m => liftIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name);
        var all = await db.RepMaxRecords.AsNoTracking().Where(r => liftIds.Contains(r.MovementId)).ToListAsync();
        return [.. recorded.OrderBy(r => names[r.MovementId], StringComparer.CurrentCulture).ThenBy(r => r.Reps).Select(r =>
            new Recorded(names[r.MovementId], r.Reps, r.LoadKg, PrRules.PrsAtTheirDate(all.Where(x => x.MovementId == r.MovementId && x.Reps == r.Reps)).GetValueOrDefault(r.Id)))];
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
        Rows = await Of(db, catalogue, settings, sessions.Take(Shown).ToList());
    }

    /// <summary>The sessions with what a card or a page shows of them.</summary>
    internal static IQueryable<Session> WithParts(IQueryable<Session> sessions) => sessions
        .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery();

    /// <summary>The rows of sessions loaded with <see cref="WithParts"/>: the list shows them as cards, the session's page as a whole.</summary>
    internal static async Task<IReadOnlyList<Row>> Of(ChalkerDbContext db, MovementCatalogue catalogue, ChalkerSettings settings, IReadOnlyList<Session> sessions)
    {
        var map = await SessionMap.Load(db, catalogue, settings.WarmupEnabled);
        var maxes = await SessionMaxes.Load(db, catalogue);
        // The names of the lifts a Renfo was planned for (ADR 0046), read once for the page.
        var lifts = sessions.Any(s => s.PlannedLifts.Length > 0)
            ? await db.Movements.AsNoTracking().Where(m => m.IsLift).ToDictionaryAsync(m => m.Id, m => m.Name)
            : [];
        return [.. sessions.Select(s =>
        {
            var parts = s.Parts.OrderBy(p => p.Position).ToList();
            // A plan has worked no muscle yet.
            return new Row(s.Id, s.PerformedOn, s.PerformedAt, s.Notes, parts, s.IsPlanned ? null : map.Of(parts, s.PerformedOn), maxes.Of(parts, s.PerformedOn), s.IsPlanned, s.PlannedSkills, [.. s.PlannedLifts.Where(lifts.ContainsKey).Select(id => lifts[id])], s.Rpe, EntryVersion.Of(s.UpdatedAt), s.AreaKey, s.IsPlanned ? null : maxes.PrSets(s));
        })];
    }
}
