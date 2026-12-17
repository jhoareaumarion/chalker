using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// « Précédents résultats » (#9, ADR 0047): the athlete's sessions holding an attempt of one benchmark, every version, newest
/// first, as cards like the sessions list's, each drawing only that benchmark's part. The best attempt of each version is
/// tagged. <c>?from=</c> is the session whose page leads here, where going back returns. Only the athlete's own sessions are
/// read (ADR 0005).
/// </summary>
internal sealed class BenchmarkHistoryModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, BenchmarkCatalogue benchmarks, ChalkerSettings settings) : PageModel
{
    public Benchmark Benchmark { get; private set; } = null!;

    public IReadOnlyList<IndexModel.Row> Rows { get; private set; } = [];

    /// <summary>The parts that are the best attempt of their version.</summary>
    public IReadOnlySet<Guid> Best { get; private set; } = new HashSet<Guid>();

    public DateOnly Today { get; private set; }

    public string BackUrl { get; private set; } = "/sessions";

    public async Task<IActionResult> OnGetAsync(string key, Guid? from)
    {
        if (benchmarks.Find(key) is not { } benchmark)
        {
            return NotFound();
        }

        Benchmark = benchmark;
        Today = await clock.Today();
        if (from is { } id && await db.Sessions.AnyAsync(s => s.Id == id))
        {
            BackUrl = IndexModel.PageUrl(id);
        }

        var sessions = await IndexModel.WithParts(db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.Parts.Any(p => p.BenchmarkKey == key))
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)).ToListAsync();
        var rows = await IndexModel.Of(db, catalogue, benchmarks, settings, User.AthleteId()!.Value, sessions);
        // Only that benchmark's parts are drawn: the others are on the session's page.
        Rows = [.. rows.Select(r =>
        {
            var parts = r.Parts.Where(p => p.BenchmarkKey == key).ToList();
            return r with { Parts = parts, Differences = r.Differences?.Where(d => parts.Any(p => p.Id == d.Key)).ToDictionary() };
        })];
        Best = BenchmarkComparison.BestOfEachVersion((await BenchmarkAttempt.Of(db)).Where(a => a.Key == key));
        return Page();
    }
}
