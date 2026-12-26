using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// « WOD libre », one question at a time (#741, ADR 0053): a new session entered in steps that the script shows one by
/// one. Nothing is sent before the summary, which posts the fields of the session form, checked as that form's are.
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class StepsModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases) : StepsFormModel(db, clock, catalogue, time, dataRequests, aliases)
{
    public override (string Heading, string Submit) Texts => ("Steps.Title", "New.Submit");

    public override bool CanPlan => true;

    public override bool FollowsDate => true;

    /// <summary>« Renfo libre » (#795): the script opens the steps on a Renfo.</summary>
    public bool Renfo => Request.Query["type"] == "accessory";

    public override string FormBackUrl => Request.Carry(Renfo ? ChoicePages.Kind : ChoicePages.Wod);

    public async Task OnGetAsync()
    {
        await Prepare();
        Date = LocalNow;
        await LoadMaxes(Today);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var result = await SaveNew();
        // A refused post shows the page again, which needs the 1RMs a Force part works its loads out from.
        if (result is PageResult)
        {
            await LoadMaxes(Today);
        }

        return result;
    }
}

/// <summary>The head of a step: the line above, which the script completes, and the question; another question for a date to come.</summary>
public sealed record StepHead(string BackUrl, string Title, string? Eyebrow = null, string? TitleAhead = null);

/// <summary>A count changed with − and + in a step, or typed.</summary>
public sealed record StepperField(string Id, string Label, string Less, string More, int Min, int Max, string? Unit = null, string? Hint = null, int By = 1);
