using Chalker.Web.Operations;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>Log a training session (#26), with the current date and time to start with.</summary>
internal sealed class NewModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests) : SessionFormModel(db, clock, catalogue, time, dataRequests)
{
    public override (string Heading, string Submit) Texts => ("New.Title", "New.Submit");

    public override bool CanPlan => true;

    /// <summary>
    /// <c>?from=id</c> starts from the parts of one of my sessions (#402), nothing saved until I confirm. Without a
    /// scored part (AMRAP, For Time, EMOM) it is for the next day at the time of the source, which makes it a plan;
    /// with one, which a plan cannot hold, it starts now. Another athlete's session starts an empty form.
    /// </summary>
    public async Task OnGetAsync(Guid? from = null)
    {
        await Prepare();
        Date = LocalNow;
        if (from is { } id && await FindWithParts(id) is { } source)
        {
            Parts = [.. source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf)];
            FillLines();
            if (!source.Parts.Any(p => p is AmrapPart or ForTimePart or EmomPart))
            {
                Date = LocalNow.Date.AddDays(1).Add(source.PerformedAt.ToTimeSpan());
            }
        }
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
