using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session (#26), with today's date to start with.</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, TimeProvider time, MovementCatalogue catalogue) : SessionFormModel(db, clock, catalogue)
{
    public override (string Heading, string Submit) Texts => ("New.Title", "New.Submit");

    public async Task OnGetAsync()
    {
        await Prepare();
        Date = Today;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await Prepare();
        if (Submit() is not { } input)
        {
            return Page();
        }

        var session = Session.Create(input, time.GetUtcNow());
        Db.Sessions.Add(session);
        await Db.SaveChangesAsync();
        return Redirect($"/sessions/{session.Id}");
    }
}
