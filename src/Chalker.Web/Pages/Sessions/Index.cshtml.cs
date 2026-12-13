using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// My sessions, newest date first, then newest created first (#30). <c>?shown=n</c> shows the first n, a multiple
/// of 20, so "the next 20" adds to the list rather than replacing it. (<c>page</c> is a route value in Razor Pages.)
/// Each card opens and closes; <c>?edit=id</c> puts the session form in place of that card, and saving or
/// cancelling returns to the list at that card (#102). Another athlete's session is not found (ADR 0005).
/// </summary>
internal sealed class IndexModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, ChalkerSettings settings) : SessionFormModel(db, clock, catalogue, time)
{
    public const int PageSize = 20;

    public sealed record Row(Guid Id, DateOnly PerformedOn, string? Notes, IReadOnlyList<SessionPart> Parts, MuscleLevels? Muscles, IReadOnlyDictionary<Guid, LiftMaxView> Maxes, bool Planned)
    {
        /// <summary>A plan whose day has come is to be validated (#204).</summary>
        public bool IsDue(DateOnly today) => Planned && PerformedOn <= today;
    }

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    /// <summary>How many rows this page may show: a multiple of <see cref="PageSize"/>.</summary>
    public int Shown { get; private set; }

    public bool HasMore { get; private set; }

    /// <summary>The session whose card shows the form, if any.</summary>
    public Guid? Editing { get; private set; }

    /// <summary>The session edited is a plan whose day has come: saving it marks it done (#204).</summary>
    private bool _validating;

    private bool _planning;

    public override bool Planning => _planning;

    public override (string Heading, string Submit) Texts => _validating ? ("Validate.Title", "Validate.Submit")
        : _planning ? ("Edit.Title.Plan", "Edit.Submit")
        : ("Edit.Title", "Edit.Submit");

    public override string? CancelUrl => Editing is { } id ? ListUrl(id) : null;

    public async Task<IActionResult> OnGetAsync(int shown = PageSize, Guid? edit = null)
    {
        await List(shown);
        if (edit is { } id)
        {
            if (await Find(id) is not { } session)
            {
                return NotFound();
            }

            await Prepare();
            Editing = id;
            Mode(session);
            Date = session.PerformedOn;
            Notes = session.Notes;
            Parts = [.. session.Parts.OrderBy(p => p.Position).Select(PartForm.From)];
            FillLines();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid edit, int shown = PageSize)
    {
        if (await Find(edit) is not { } session)
        {
            return NotFound();
        }

        Editing = edit;
        await Prepare();
        Mode(session);
        if (await Submit() is not { } input)
        {
            await List(shown);
            return Page();
        }

        session.Replace(input, Now);
        await Db.SaveChangesAsync();
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        return GoTo(ListUrl(edit));
    }

    /// <summary>The list at a session's card.</summary>
    public string ListUrl(Guid id) => Shown > PageSize ? $"/sessions?shown={Shown}#session-{id}" : $"/sessions#session-{id}";

    /// <summary>The list with a session's card replaced by its form.</summary>
    public string EditUrl(Guid id) => Shown > PageSize ? $"/sessions?shown={Shown}&edit={id}#session-{id}" : $"/sessions?edit={id}#session-{id}";

    /// <summary>
    /// The list at a session's card from another page, showing enough rows to hold it: the sessions of later dates
    /// and those of its date come first.
    /// </summary>
    public static async Task<string> CardUrl(ChalkerDbContext db, Session session)
    {
        var (date, created) = (session.PerformedOn, session.CreatedAt);
        var before = await db.Sessions.CountAsync(s => s.PerformedOn > date || (s.PerformedOn == date && s.CreatedAt > created));
        var shown = ((before / PageSize) + 1) * PageSize;
        return shown > PageSize ? $"/sessions?shown={shown}#session-{session.Id}" : $"/sessions#session-{session.Id}";
    }

    private async Task List(int shown)
    {
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        ReadToday();
        var sessions = await Db.Sessions.AsNoTracking()
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Take(Shown + 1)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .ToListAsync();
        HasMore = sessions.Count > Shown;
        var map = await SessionMap.Load(Db, Catalogue, settings.WarmupEnabled);
        var maxes = await SessionMaxes.Load(Db, Catalogue);
        Rows = [.. sessions.Take(Shown).Select(s =>
        {
            var parts = s.Parts.OrderBy(p => p.Position).ToList();
            // A plan has worked no muscle yet.
            return new Row(s.Id, s.PerformedOn, s.Notes, parts, s.IsPlanned ? null : map.Of(parts, s.PerformedOn), maxes.Of(parts, s.PerformedOn), s.IsPlanned);
        })];
    }

    /// <summary>Before its day a plan stays one; from that day on, saving validates it.</summary>
    private void Mode(Session session)
    {
        _validating = session.IsPlanned && session.PerformedOn <= Today;
        _planning = session.IsPlanned && !_validating;
    }

    private async Task<Session?> Find(Guid id) => await Db.Sessions
        .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery()
        .SingleOrDefaultAsync(s => s.Id == id);
}
