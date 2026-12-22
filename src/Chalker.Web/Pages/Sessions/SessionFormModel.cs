using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The session form, shared by logging (#26) and editing (#34) a session: 1 to 10 parts of any type (#31, #38,
/// #43, #60). Adding, moving, removing a part, changing its type, adding or removing a set and the movement picker are round trips that
/// return the same form with what was typed, without saving.
/// </summary>
internal abstract class SessionFormModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests) : PageModel
{
    /// <summary>The date and time of the session, as the athlete reads them on their clock (ADR 0018).</summary>
    [BindProperty]
    public DateTime? Date { get; set; }

    [BindProperty]
    public string? Notes { get; set; }

    /// <summary>The rating of the effort of a done session (#391).</summary>
    [BindProperty]
    public int? Rpe { get; set; }

    [BindProperty]
    public List<PartForm> Parts { get; set; } = [new()];

    /// <summary>The structural button pressed, if any (see <see cref="PartActions"/>).</summary>
    [BindProperty]
    public string? Action { get; set; }

    public IReadOnlyList<FormError> Errors { get; private set; } = [];

    /// <summary>The state of the session an edit form was made from (#200); none for a new one.</summary>
    [BindProperty]
    public string? Version { get; set; }

    /// <summary>The resource key of what to say about a photo that gave nothing, shown above the empty form (#425).</summary>
    public string? PhotoNotice { get; protected set; }

    /// <summary>What to say when the session changed since.</summary>
    public string? Conflict { get; protected set; }

    /// <summary>The session edited, which names where the form is queued and where it goes back to.</summary>
    public virtual Guid? SessionId => null;

    /// <summary>The name of a planned Renfo (#306), which the entry waiting to be sent says in place of its Renfo parts.</summary>
    public string? RenfoName { get; protected set; }

    /// <summary>"Now" in the configured zone, to the minute: what a new session starts with.</summary>
    public DateTime LocalNow { get; private set; }

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    /// <summary>The IANA name of that zone, for a copy of the form opened on a later day (#199).</summary>
    public string Zone { get; private set; } = "";

    /// <summary>The movement catalogue: the lifts of a Strength part (#43), the picker of the other parts (#60).</summary>
    public MovementChoices Choices { get; private set; } = null!;

    /// <summary>Where "Annuler" leads, when the form shows one, under a heading of the page's own (#204).</summary>
    public virtual string? CancelUrl => null;

    /// <summary>Where the back arrow of the form leads, when the form has no <see cref="CancelUrl"/>.</summary>
    public virtual string FormBackUrl => "/sessions";

    /// <summary>The form holds a plan (#204): dated today or later, every type offered but no score (ADR 0049).</summary>
    public virtual bool Planning => false;

    /// <summary>
    /// The form of a new session (ADR 0052): its score, its RPE and its button follow its date, by the script; without it
    /// every field shows.
    /// </summary>
    public virtual bool FollowsDate => false;

    /// <summary>The resource key of the line above the heading, if any.</summary>
    public virtual string? Eyebrow => null;

    /// <summary>A date and time to come make the session a plan (#257), instead of being refused.</summary>
    public virtual bool CanPlan => false;

    /// <summary>The form holds a proposed Renfo (#252): its movement lines can be changed in one tap.</summary>
    public virtual bool Proposing => false;

    /// <summary>The resource keys of the page heading and of the save button.</summary>
    public abstract (string Heading, string Submit) Texts { get; }

    /// <summary>One of my sessions with its parts and what they hold; null for another athlete's or an unknown one (ADR 0005).</summary>
    protected async Task<Session?> FindWithParts(Guid id) => await db.Sessions
        .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery()
        .SingleOrDefaultAsync(s => s.Id == id);

    protected ChalkerDbContext Db => db;

    protected static bool IsScored(Session session) => session.Parts.Any(p => p is AmrapPart or ForTimePart or EmomPart);

    /// <summary>
    /// When one of my sessions is done again (#402): now with a scored part, to log a WOD done again, else the next day at the
    /// time it was done, which makes it a plan.
    /// </summary>
    protected DateTime DateToDoAgain(Session source) => IsScored(source) ? LocalNow : LocalNow.Date.AddDays(1).Add(source.PerformedAt.ToTimeSpan());

    /// <summary>The seeded benchmarks (ADR 0047), which a part's mark is checked against.</summary>
    public BenchmarkCatalogue Benchmarks => HttpContext.RequestServices.GetRequiredService<BenchmarkCatalogue>();

    protected MovementCatalogue Catalogue => catalogue;

    public DateTimeOffset Now => time.GetUtcNow();

    /// <summary>The id of the field an error belongs to, for the summary links and the messages under the fields.</summary>
    public static string FieldOf(FormError error) => error switch
    {
        { Part: { } part } => $"p{part + 1}-{PartFormView.FieldOf(error)}",
        { Code: SessionError.DateRequired or SessionError.DateInFuture or SessionError.DateInPast } => "date",
        { Code: SessionError.PartCountInvalid or SessionError.OnlyRests } => "add-h",
        _ => "notes",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => e.Part is null && FieldOf(e) == field).Select(e => (SessionError?)e.Code).FirstOrDefault();

    public PartFormView PartView(int index) => new(Parts[index], index, Parts.Count, [.. Errors.Where(e => e.Part == index)], Choices, Athlete is { } a ? a.DefaultFor : null, Planning, Proposing, line => CanDraw(Parts[index], line), FollowsDate, line => HoldOf(Parts[index], line));

    /// <summary>The load proposed for the loaded hold on this line (#714); null for another movement, or a form that proposes none.</summary>
    protected virtual HoldLoad? HoldOf(PartForm part, int line) => null;

    /// <summary>An empty part, for the template the script copies to add one.</summary>
    public PartFormView NewPartView() => new(new PartForm(), 0, 1, [], Choices, Athlete is { } a ? a.DefaultFor : null, Planning, Proposing, FollowsDate: FollowsDate);

    /// <summary>
    /// The lines and the picker the script copies into a part: one line per kind of movement, with its defaults, and
    /// the picker open, rendered as the others are.
    /// </summary>
    public PartFormView LineSamples()
    {
        var (choices, samples) = Choices.WithSamples();
        var part = new PartForm
        {
            Movements = [.. samples.Select(s => s.Id.ToString())],
            Reps = [.. samples.Select(s => s.IsRest ? null : PartForm.DefaultReps)],
            Open = [.. samples.Select(_ => true)],
            Picking = true,
        };
        var view = new PartFormView(part, 0, 1, [], choices, Athlete is { } a ? a.DefaultFor : null, Planning, Proposing, _ => true);
        part.OneQuantityPerLine(choices, view.DefaultFor);
        return view;
    }

    /// <summary>The signed-in athlete, for the defaults of standard quantities (#98).</summary>
    protected Athlete? Athlete { get; private set; }

    protected async Task Prepare()
    {
        var now = (await clock.Now()).DateTime;
        LocalNow = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
        Zone = (await clock.Zone()).Id;
        Choices = new MovementChoices(await db.Movements.AsNoTracking().ToListAsync(), catalogue);
        var id = User.AthleteId();
        Athlete = id is null ? null : await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
    }

    /// <summary>
    /// Applies the structural button pressed, or checks the form. Returns the input to save, or null when the
    /// form must be shown again (after a structural button, or with <see cref="Errors"/>).
    /// </summary>
    protected async Task<SessionInput.Valid?> Submit()
    {
        if (Parts.Count == 0)
        {
            Parts.Add(new());
        }

        await ResolveNewMovements();

        foreach (var part in Parts)
        {
            part.ShareUnits();
        }

        if (Action is ['m', 'v', '-', 'n', 'e', 'w', '-', .. var number]
            && int.TryParse(number, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var partNumber)
            && partNumber >= 1 && partNumber <= Parts.Count)
        {
            await AddMissingMovement(partNumber - 1);
            FillLines();
            return null;
        }

        if (Proposing && Action?.Split('-', 4) is ["mv", "random", var drawPart, var drawLine]
            && int.TryParse(drawPart, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var drawNumber)
            && drawNumber >= 1 && drawNumber <= Parts.Count
            && int.TryParse(drawLine, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var lineNumber)
            && lineNumber >= 1 && lineNumber <= Parts[drawNumber - 1].Movements.Count)
        {
            await Draw(Parts[drawNumber - 1], lineNumber - 1);
            FillLines();
            return null;
        }

        if (Action?.Split('-', 4) is ["mv", "swap", var swapPart, var movementId]
            && int.TryParse(swapPart, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var swapNumber)
            && swapNumber >= 1 && swapNumber <= Parts.Count)
        {
            if (Choices.Find(movementId) is { } choice)
            {
                var swapped = Parts[swapNumber - 1];
                var line = swapped.Replacing;
                var old = Replacing(swapped);
                swapped.Replace(choice, Choices, PartView(swapNumber - 1).DefaultFor);
                await Replaced(swapped, line, old);
            }

            FillLines();
            return null;
        }

        if (Action?.Split('-', 5) is ["mv", "unk", var unknownKind, var unknownPart, var unknownLine]
            && int.TryParse(unknownPart, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var unknownNumber)
            && unknownNumber >= 1 && unknownNumber <= Parts.Count
            && int.TryParse(unknownLine, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var unknownIndex)
            && unknownIndex >= 0 && unknownIndex < Parts[unknownNumber - 1].Unresolved.Count)
        {
            await Resolve(Parts[unknownNumber - 1], unknownIndex, create: unknownKind == "create");
            FillLines();
            return null;
        }

        if (Action is not null)
        {
            PartActions.Apply(Parts, Action);
            FillLines();
            return null;
        }

        FillLines();

        // A date the browser mangled does not bind and arrives as null: it is reported as missing.
        var (input, errors) = SessionInput.Validate(Date, Notes, [.. Parts.Select(p => p.ToFields(Choices))], LocalNow, Planning, CanPlan, Benchmarks);
        // A movement read from a photo that is still unknown stops the save, whatever else is right (#427).
        var unresolved = Parts.Select((p, i) => (p, i)).Where(x => x.p.Unresolved.Count > 0).Select(x => new FormError(x.i, SessionError.MovementUnresolved)).ToList();
        Errors = [.. errors, .. unresolved];
        return input is null || unresolved.Count > 0 ? null : input with { Rpe = Rpe };
    }

    /// <summary>
    /// Resolves a movement read from a photo that the catalogue lacked (#427): created (for every athlete, as with
    /// the picker's "new movement") or replaced by the catalogue movement chosen, then added as a line with the reps and
    /// load read. A name of the wrong length is not created and the line stays unknown.
    /// </summary>
    private async Task Resolve(PartForm part, int index, bool create)
    {
        var unknown = part.Unresolved[index];
        MovementChoice? choice;
        if (create)
        {
            var name = unknown.Name?.Trim() ?? "";
            choice = !Movement.IsValidName(name) ? null : Existing(name) ?? await AddToCatalogue(name);
        }
        else
        {
            choice = Choices.Find(unknown.Pick ?? "");
        }

        if (choice is not null && part.AddLine(choice, unknown.RepList, unknown.LoadValue))
        {
            part.Unresolved.RemoveAt(index);
        }
    }

    /// <summary>Whether <see cref="Draw"/> would find another movement for a line.</summary>
    protected virtual bool CanDraw(PartForm part, int line) => false;

    /// <summary>Replaces the movement of a line by another drawn at random; only a proposal offers it.</summary>
    protected virtual Task Draw(PartForm part, int line) => Task.CompletedTask;

    /// <summary>What a page does once the picker has replaced the movement <paramref name="old"/> of a line.</summary>
    protected virtual Task Replaced(PartForm part, int? line, MovementChoice? old) => Task.CompletedTask;

    /// <summary>The movement of the line the picker is about to replace.</summary>
    private MovementChoice? Replacing(PartForm part) =>
        part.Replacing is { } line && line >= 0 && line < part.Movements.Count ? Choices.Find(part.Movements[line]) : null;

    /// <summary>Gives every movement line of the form exactly one quantity, with its defaults (#120).</summary>
    protected void FillLines()
    {
        for (var i = 0; i < Parts.Count; i++)
        {
            Parts[i].OneQuantityPerLine(Choices, PartView(i).DefaultFor);
        }
    }

    /// <summary>
    /// A movement line added in the browser for a movement the catalogue lacked names it <c>new:Sandbag carry</c>
    /// (#199): the movement of that name is used, added first when no one has added it since.
    /// </summary>
    protected async Task ResolveNewMovements()
    {
        foreach (var part in Parts)
        {
            for (var line = 0; line < part.Movements.Count; line++)
            {
                if (part.Movements[line] is not { } value || !value.StartsWith(PartForm.NewPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var name = value[PartForm.NewPrefix.Length..].Trim();
                if (!Movement.IsValidName(name))
                {
                    continue;
                }

                var existing = Existing(name) ?? await AddToCatalogue(name);
                part.Movements[line] = existing.Id.ToString();
            }
        }
    }

    /// <summary>The movement of an id, or of a name the catalogue lacked (<c>new:Sandbag carry</c>), then added; null for neither.</summary>
    protected async Task<MovementChoice?> ChoiceOf(string given)
    {
        if (!given.StartsWith(PartForm.NewPrefix, StringComparison.Ordinal))
        {
            return Choices.Find(given);
        }

        var name = given[PartForm.NewPrefix.Length..].Trim();
        return Movement.IsValidName(name) ? Existing(name) ?? await AddToCatalogue(name) : null;
    }

    /// <summary>The movement of that name, added by the athlete unless another athlete was quicker.</summary>
    private async Task<MovementChoice> AddToCatalogue(string name)
    {
        var movement = Movement.AddedBy(User.AthleteId()!.Value, name, isLift: false, time.GetUtcNow());
        db.Movements.Add(movement);
        var added = true;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            added = false;
        }

        if (added)
        {
            await dataRequests.Request(movement.Id, movement.Name, isLift: false);
        }

        await Prepare();
        return Existing(name)!;
    }

    /// <summary>
    /// Adds a movement the catalogue lacks (#62): to the catalogue for every athlete, as a movement that is not a
    /// lift and has no muscle levels, its author kept for the operator only (#27); then to the part, on the line being
    /// replaced (#172) or at the end, and the picker closes. A name of the wrong length, or one a movement or lift already has, is refused on the picker.
    /// </summary>
    private async Task AddMissingMovement(int index)
    {
        var part = Parts[index];
        var name = part.NewName?.Trim() ?? "";
        if (!Movement.IsValidName(name))
        {
            part.NewError = NewMovementError.NameLength;
            return;
        }

        if (Existing(name) is { } existing)
        {
            (part.NewError, part.Existing) = (NewMovementError.Duplicate, existing);
            return;
        }

        var movement = Movement.AddedBy(User.AthleteId()!.Value, name, isLift: false, time.GetUtcNow());
        db.Movements.Add(movement);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another athlete added the same name in the meantime.
            db.ChangeTracker.Clear();
            await Prepare();
            (part.NewError, part.Existing) = (NewMovementError.Duplicate, Existing(name));
            return;
        }

        await dataRequests.Request(movement.Id, movement.Name, isLift: false);
        await Prepare();
        if (part.Replacing is { } line)
        {
            var old = Replacing(part);
            part.Replace(Choices.Find(movement.Id.ToString())!, Choices, PartView(index).DefaultFor);
            await Replaced(part, line, old);
        }
        else if (part.Movements.Count < PartMovement.MaxPerPart)
        {
            part.AlignReps();
            part.Movements.Add(movement.Id.ToString());
            part.Reps.Add(PartForm.DefaultReps);
            part.Open.Add(true);
            part.LastRound.Add(null);
        }

        (part.Picking, part.Query, part.NewName, part.Added) = (false, null, null, movement.Name);
        part.Add.Clear();
    }

    /// <summary>Saves the new session posted, or shows the form again with what is wrong.</summary>
    protected async Task<IActionResult> SaveNew()
    {
        await Prepare();
        if (await Submit() is not { } input)
        {
            return Page();
        }

        var session = Session.Create(input, Now);
        db.Sessions.Add(session);
        var recorded = await PrRecorder.Apply(db, session, Now);
        await db.SaveChangesAsync();
        PrRecorder.Tell(TempData, recorded, Request);
        PrRecorder.TellToTry(TempData, Request, session);
        return ShowSession(session);
    }

    /// <summary>Goes to the saved session's page (#558).</summary>
    protected IActionResult ShowSession(Session session) => GoTo(IndexModel.PageUrl(session.Id));

    /// <summary>
    /// Goes to a page. A request from htmx would follow a redirect inside the form region, so it is told to load the
    /// page instead (HX-Redirect).
    /// </summary>
    protected IActionResult GoTo(string url)
    {
        if (!Request.Headers.ContainsKey("HX-Request"))
        {
            return Redirect(url);
        }

        Response.Headers["HX-Redirect"] = url;
        return new NoContentResult();
    }

    private MovementChoice? Existing(string name) =>
        Choices.All.FirstOrDefault(m => Movement.KeyOf(m.Name) == Movement.KeyOf(name));
}
