using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// One session on a page of its own (#558): all that its card on the list showed when it opened, and its actions. The
/// list leads here; going back returns to the list at the session's card. Another athlete's session is not found
/// (ADR 0005).
/// </summary>
internal sealed class DetailModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, BenchmarkCatalogue benchmarks, ChalkerSettings settings, PartText partText, WatchCheck check, IStringLocalizer<Resources.Sessions> text) : PageModel
{
    public IndexModel.Row Row { get; private set; } = null!;

    public DateOnly Today { get; private set; }

    /// <summary>The session as loaded, which the text to share is written from (#1000).</summary>
    public Session Session { get; private set; } = null!;

    /// <summary>The list at the session's card.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    /// <summary>The PRs the save that landed here has recorded, told once (#545).</summary>
    public IReadOnlyList<IndexModel.Recorded> PrsRecorded { get; private set; } = [];

    /// <summary>The lifts a WOD set of this session raised a PR to attempt for, told once after the save (#875).</summary>
    public IReadOnlyList<Prs.PrTryLine> PrsToTry { get; private set; } = [];

    /// <summary>The comparison of each attempt of a benchmark of the session with the athlete's previous ones (#9), in the order of its parts.</summary>
    public IReadOnlyList<ComparisonView> Comparisons { get; private set; } = [];

    /// <summary>"Jackie · Rx", told once after a part was marked (#602).</summary>
    public string? Marked { get; private set; }

    /// <summary>The watch app connected (#902): with one, « Effort » offers to link a workout; null without.</summary>
    public ConnectedWatches? Watch { get; private set; }

    /// <summary>The « Montre » block of the workout linked to the session (#901), shown and dissociable with or without a watch app connected.</summary>
    public WatchBlock? Linked { get; private set; }

    /// <summary>The workout proposed to the session, when nothing is linked and a watch app is connected.</summary>
    public WorkoutView? Proposed { get; private set; }

    /// <summary>The provider of the workout just dissociated, told once.</summary>
    public string? Unlinked { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var session = await IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => s.Id == id)).SingleOrDefaultAsync();
        if (session is null)
        {
            return NotFound();
        }

        Session = session;
        Marked = TempData["BenchmarkMarked"] as string;
        Today = await clock.Today();
        PrsRecorded = await IndexModel.LoadRecorded(db, TempData, HttpContext);
        PrsToTry = await IndexModel.LoadToTry(db, catalogue, TempData, Today);
        Row = (await IndexModel.Of(db, catalogue, benchmarks, settings, User.AthleteId()!.Value, [session]))[0];
        if (!session.IsPlanned && Row.Parts.Any(p => p.BenchmarkKey is not null))
        {
            Comparisons = await Compare(session);
        }

        BackUrl = await IndexModel.CardUrl(db, session);
        if (!session.IsPlanned)
        {
            await LoadWatch(session.Id);
        }

        return Page();
    }

    private async Task LoadWatch(Guid sessionId)
    {
        Unlinked = TempData["WorkoutUnlinked"] as string;
        var zone = await clock.Zone();
        if (Row.Watch is { } linked)
        {
            // Each watch has its own choice of sensor (ADR 0062 section 3).
            var athlete = await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == User.AthleteId()!.Value);
            var sensor = WearableApp.Find(linked.Provider)?.SensorOf(athlete);
            Linked = WatchBlock.Of(linked, zone, text, sensor);
            return;
        }

        Watch = await db.ConnectedWatch(User.AthleteId()!.Value);
        if (Watch is not null && await db.ProposedWorkout(sessionId, zone) is { } proposed)
        {
            Proposed = WorkoutView.Of(proposed, zone, text);
        }

        // #903: nothing linked nor proposed, its workout may not have arrived yet. Checked for the next view, without
        // slowing this one.
        if (Watch is not null && Proposed is null && IndexModel.MayAwaitWorkout(Row, Today))
        {
            check.Open(User.AthleteId()!.Value);
        }
    }

    private async Task<IReadOnlyList<ComparisonView>> Compare(Session session)
    {
        var attempts = await BenchmarkAttempt.Of(db);
        var loads = (await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == User.AthleteId()!.Value)).Sex;
        var views = new List<ComparisonView>();
        foreach (var part in Row.Parts)
        {
            if (partText.BenchmarkOf(part) is { } of && attempts.FirstOrDefault(a => a.Part.Id == part.Id) is { } attempt)
            {
                views.Add(ComparisonView.Of(BenchmarkComparison.Of(attempt, attempts), attempts, of.Benchmark, loads, partText, text, session.Id));
            }
        }

        return views;
    }
}
