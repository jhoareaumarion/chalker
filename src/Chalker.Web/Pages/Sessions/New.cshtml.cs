using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session with one Free-form part (#26).</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, TimeProvider time) : PageModel
{
    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Title { get; set; }

    [BindProperty]
    public string? Notes { get; set; }

    [BindProperty]
    public string? Description { get; set; }

    public IReadOnlyList<SessionError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    /// <summary>The id of the field an error belongs to, for the summary links and the messages under the fields.</summary>
    public static string FieldOf(SessionError error) => error switch
    {
        SessionError.DateRequired or SessionError.DateInFuture => "date",
        SessionError.TitleTooLong => "title",
        SessionError.NotesTooLong => "notes",
        _ => "p1-desc",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => FieldOf(e) == field).Cast<SessionError?>().FirstOrDefault();

    public void OnGet()
    {
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        Date = Today;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Today = DateOnly.FromDateTime(clock.Now.DateTime);
        // A date the browser mangled does not bind and arrives as null: it is reported as missing.
        var (input, errors) = SessionInput.Validate(Date, Title, Notes, Description, Today);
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
}
