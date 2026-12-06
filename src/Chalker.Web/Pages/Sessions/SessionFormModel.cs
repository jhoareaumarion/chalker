using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The session form, shared by logging (#26) and editing (#34) a session: 1 to 10 parts of any type (#31, #38,
/// #43, #60). Adding, moving, removing a part, changing its type, adding or removing a set and the movement picker are round trips that
/// return the same form with what was typed, without saving.
/// </summary>
internal abstract class SessionFormModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue) : PageModel
{
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Title { get; set; }

    [BindProperty]
    public string? Notes { get; set; }

    [BindProperty]
    public List<PartForm> Parts { get; set; } = [new()];

    /// <summary>The structural button pressed, if any (see <see cref="PartActions"/>).</summary>
    [BindProperty]
    public string? Action { get; set; }

    public IReadOnlyList<FormError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    /// <summary>The movement catalogue: the lifts of a Strength part (#43), the picker of the other parts (#60).</summary>
    public MovementChoices Choices { get; private set; } = null!;

    /// <summary>The resource keys of the page heading and of the save button.</summary>
    public abstract (string Heading, string Submit) Texts { get; }

    protected ChalkerDbContext Db => db;

    /// <summary>The id of the field an error belongs to, for the summary links and the messages under the fields.</summary>
    public static string FieldOf(FormError error) => error switch
    {
        { Part: { } part } => $"p{part + 1}-{PartFormView.FieldOf(error)}",
        { Code: SessionError.DateRequired or SessionError.DateInFuture } => "date",
        { Code: SessionError.TitleTooLong } => "title",
        { Code: SessionError.PartCountInvalid } => "add-h",
        _ => "notes",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => e.Part is null && FieldOf(e) == field).Select(e => (SessionError?)e.Code).FirstOrDefault();

    public PartFormView PartView(int index) => new(Parts[index], index, Parts.Count, [.. Errors.Where(e => e.Part == index)], Choices);

    protected async Task Prepare()
    {
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        Choices = new MovementChoices(await db.Movements.AsNoTracking().ToListAsync(), catalogue);
    }

    /// <summary>
    /// Applies the structural button pressed, or checks the form. Returns the input to save, or null when the
    /// form must be shown again (after a structural button, or with <see cref="Errors"/>).
    /// </summary>
    protected SessionInput.Valid? Submit()
    {
        if (Parts.Count == 0)
        {
            Parts.Add(new());
        }

        if (Action is not null)
        {
            PartActions.Apply(Parts, Action);
            return null;
        }

        // A date the browser mangled does not bind and arrives as null: it is reported as missing.
        var (input, errors) = SessionInput.Validate(Date, Title, Notes, [.. Parts.Select(p => p.ToFields(Choices))], Today);
        Errors = errors;
        return input;
    }
}
