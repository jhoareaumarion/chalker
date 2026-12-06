using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Log a training session (#26) of 1 to 10 parts of any type (#31, #38). Adding, moving, removing a part or
/// changing its type is a round trip that returns the same form with what was typed, without saving.
/// </summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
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

    /// <summary>The lifts a Strength part can pick, by name (#43, ADR 0013).</summary>
    public IReadOnlyList<(Guid Id, string Name)> Lifts { get; private set; } = [];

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

    public PartFormView PartView(int index) => new(Parts[index], index, Parts.Count, [.. Errors.Where(e => e.Part == index)], Lifts);

    public async Task OnGetAsync()
    {
        await Prepare();
        Date = Today;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await Prepare();
        if (Parts.Count == 0)
        {
            Parts.Add(new());
        }

        if (Action is not null)
        {
            PartActions.Apply(Parts, Action);
            return Page();
        }

        // A date the browser mangled does not bind and arrives as null: it is reported as missing.
        var (input, errors) = SessionInput.Validate(Date, Title, Notes, [.. Parts.Select(p => p.ToFields(Lifts.Select(l => l.Id).ToHashSet()))], Today);
        if (input is null)
        {
            Errors = errors;
            return Page();
        }

        var session = Session.Create(input, time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync();
        return Redirect($"/sessions/{session.Id}");
    }

    private async Task Prepare()
    {
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).OrderBy(m => m.NameKey).Select(m => new { m.Id, m.Name }).ToListAsync();
        Lifts = [.. lifts.Select(l => (l.Id, l.Name))];
    }
}
