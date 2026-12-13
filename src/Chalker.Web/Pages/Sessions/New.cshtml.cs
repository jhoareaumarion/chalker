using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session (#26), with the current date and time to start with.</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time) : SessionFormModel(db, clock, catalogue, time)
{
    public override (string Heading, string Submit) Texts => ("New.Title", "New.Submit");

    public override bool CanPlan => true;

    public async Task OnGetAsync()
    {
        await Prepare();
        Date = LocalNow;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await Prepare();
        if (await Submit() is not { } input)
        {
            return Page();
        }

        var session = Session.Create(input, Now);
        Db.Sessions.Add(session);
        await Db.SaveChangesAsync();
        return await ShowSession(session);
    }
}
