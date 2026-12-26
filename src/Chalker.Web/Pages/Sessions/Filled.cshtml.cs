using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A new session that opens already filled, in the pages of a correction (ADR 0054, mockup #794): « Refaire un autre
/// jour » (#796) and the version chosen of a benchmark (#797). Nothing is saved before the athlete confirms. Without the session to start from, the page is the copy
/// kept for offline use: an entry that waits on the phone is corrected there.
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class FilledModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases, PartText text, IStringLocalizer<Resources.Sessions> words) : FilledFormModel(db, clock, catalogue, time, dataRequests, aliases, text)
{
    public const string Path = "/sessions/new/filled";

    /// <summary>« Refaire un autre jour » on one of my sessions.</summary>
    public static string Again(Guid id) => $"{Path}?from={id}";

    public override (string Heading, string Submit) Texts => ("Filled.Again", "New.Submit");

    public override bool CanPlan => true;

    public override bool FollowsDate => true;

    private string _back = "/sessions";

    public override string FormBackUrl => _back;

    public override string FullUrl => $"/sessions/new{Request.QueryString}";

    public async Task<IActionResult> OnGetAsync(Guid? from = null, string? benchmark = null, string? version = null)
    {
        await Prepare();
        await LoadMaxes(Today);
        Title = words["Filled.Again"];
        Date = LocalNow;
        return await Open(from, benchmark, version) ?? Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid? from = null, string? benchmark = null, string? version = null)
    {
        var result = await SaveNew();
        // A refused post shows the page again, with what the script posted.
        if (result is PageResult)
        {
            var date = Date;
            await LoadMaxes(Today);
            Title = words["Filled.Again"];
            await Open(from, benchmark, version);
            Date = date;
        }

        return result;
    }

    /// <summary>What the address asks for; where to go instead when it cannot be shown here.</summary>
    private async Task<IActionResult?> Open(Guid? from, string? benchmark, string? version)
    {
        if (benchmark is not null || version is not null)
        {
            if (Benchmarks.Find(benchmark) is not { } found || BenchmarkCatalogue.LevelFromCode(version) is not { } level)
            {
                return Redirect(Request.Carry(BenchmarkPages.Catalogue));
            }

            _back = Request.Carry(BenchmarkPages.Versions(found.Key, level));
            if (Athlete?.Sex is not { } loads)
            {
                return Redirect(_back);
            }

            Title = words["Filled.Benchmark", Text.BenchmarkName(found, found.Version(level))];
            SessionJson = JsonOf([PartForm.ForBenchmark(found, found.Version(level), loads, Choices)], null, "end");
        }
        else if (from is { } id)
        {
            if (await FindWithParts(id) is not { } source)
            {
                return Redirect(ChoicePages.Kind);
            }

            Date = DateToDoAgain(source);
            Fill(source);
        }
        else
        {
            return null;
        }

        return SessionJson is null ? Redirect(FullUrl) : null;
    }

    private void Fill(Session source)
    {
        _back = IndexModel.PageUrl(source.Id);
        var day = source.PerformedOn.ToString("ddd d MMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
        SessionJson = JsonOf([.. source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf)], words[IsScored(source) ? "Filled.Again.Said.Score" : "Filled.Again.Said", day], "edit");
    }
}
