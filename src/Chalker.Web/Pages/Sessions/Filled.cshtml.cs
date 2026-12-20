using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A new session that opens already filled, in the pages of a correction (ADR 0054, mockup #794): « Refaire un autre
/// jour » (#796). Nothing is saved before the athlete confirms. Without the session to start from, the page is the copy
/// kept for offline use: an entry that waits on the phone is corrected there.
/// </summary>
internal sealed class FilledModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases, PartText text, IStringLocalizer<Resources.Sessions> words) : StepsFormModel(db, clock, catalogue, time, dataRequests, aliases)
{
    public const string Path = "/sessions/new/filled";

    /// <summary>« Refaire un autre jour » on one of my sessions.</summary>
    public static string Again(Guid id) => $"{Path}?from={id}";

    public override (string Heading, string Submit) Texts => ("Filled.Again", "New.Submit");

    public override bool CanPlan => true;

    public override bool FollowsDate => true;

    private string _back = "/sessions";

    public override string FormBackUrl => _back;

    /// <summary>The same entry in the long form, without script.</summary>
    public string FullUrl => $"/sessions/new{Request.QueryString}";

    /// <summary>What the session starts from, for the script; null on the copy kept for offline use.</summary>
    public string? SessionJson { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid? from = null)
    {
        await Prepare();
        await LoadMaxes(Today);
        Date = LocalNow;
        if (from is { } id)
        {
            if (await FindWithParts(id) is not { } source)
            {
                return Redirect(ChoicePages.Kind);
            }

            Date = DateToDoAgain(source);
            Fill(source);
            if (SessionJson is null)
            {
                return Redirect(FullUrl);
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid? from = null)
    {
        var result = await SaveNew();
        // A refused post shows the page again, with what the script posted.
        if (result is PageResult)
        {
            await LoadMaxes(Today);
            if (from is { } id && await FindWithParts(id) is { } source)
            {
                Fill(source);
            }
        }

        return result;
    }

    private void Fill(Session source)
    {
        _back = IndexModel.PageUrl(source.Id);
        var day = source.PerformedOn.ToString("ddd d MMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
        SessionJson = JsonOf([.. source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf)], words["Filled.Again"], words[IsScored(source) ? "Filled.Again.Said.Score" : "Filled.Again.Said", day]);
    }

    /// <summary>
    /// The parts as a plan of them would be saved, which has no score, then as the steps hold it: an older way of writing a
    /// part is read as it is converted at each save (#791). Null when a rule of today refuses one of them.
    /// </summary>
    private string? JsonOf(IReadOnlyList<PartForm> forms, string title, string? said)
    {
        var (input, _) = SessionInput.Validate(LocalNow.AddDays(1), null, [.. forms.Select(p => p.ToFields(Choices))], LocalNow, planned: true, canPlan: true, Benchmarks);
        return input is not null && SessionSteps.Of(Session.Create(input, Now), Choices, lift => (MaxOf(lift), IsEstimated(lift)), part => text.BenchmarkOf(part) is { } of ? text.BenchmarkName(of.Benchmark, of.Version) : null) is { } parts
            ? System.Text.Json.JsonSerializer.Serialize(new { parts, title, said }, System.Text.Json.JsonSerializerOptions.Web)
            : null;
    }
}
