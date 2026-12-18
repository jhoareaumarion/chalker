using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Step 1 of a session started from a benchmark (#601, ADR 0047): the catalogue grouped by type, with the athlete's latest
/// result and its version at the right of each row. <c>?q=</c> keeps the benchmarks whose name or Rx movements contain the
/// text, case, accents and hyphens ignored: what the script does at each keystroke, and what a browser without it gets.
/// </summary>
internal sealed class BenchmarksModel(ChalkerDbContext db, BenchmarkCatalogue catalogue, PartText partText, IStringLocalizer<Resources.Sessions> text) : PageModel
{
    public sealed record Row(string Key, string Name, string Summary, string? Latest, string Search, bool Matches);

    /// <summary>The group types in the order For Time, AMRAP, EMOM, each with its rows; a group with none is hidden.</summary>
    public IReadOnlyList<(PartType Type, IReadOnlyList<Row> Rows)> Groups { get; private set; } = [];

    public string? Filter { get; private set; }

    /// <summary><c>?plan=1</c> (#647, ADR 0049): the catalogue of a benchmark to plan, carried along the steps.</summary>
    public bool Plan => Request.Query["plan"] == "1";

    public int Total => catalogue.All.Count;

    public async Task OnGetAsync(string? q = null)
    {
        Filter = string.IsNullOrWhiteSpace(q) ? null : q.Trim()[..Math.Min(q.Trim().Length, 60)];
        var key = MovementChoices.SearchKey(Filter ?? "");
        var latest = (await BenchmarkAttempt.Of(db)).GroupBy(a => a.Key).ToDictionary(g => g.Key, g => g.Last());
        var rows = catalogue.All.Select(b =>
        {
            var rx = b.Version(BenchmarkLevel.Rx);
            var search = MovementChoices.SearchKey(b.Name + " " + string.Join(' ', rx.Lines.Select(l => l.Movement)));
            var result = latest.GetValueOrDefault(b.Key) is { } a && partText.Score(a.Part) is { } score ? $"{score} · {text["Benchmark.Level." + BenchmarkCatalogue.Code(a.Level)]}" : null;
            return (b.Type, Row: new Row(b.Key, b.Name, BenchmarkText.Summary(b, rx, null, text), result, search, search.Contains(key, StringComparison.Ordinal)));
        }).ToList();
        Groups = [.. new[] { PartType.ForTime, PartType.Amrap, PartType.Emom }.Select(t => (t, (IReadOnlyList<Row>)[.. rows.Where(r => r.Type == t).Select(r => r.Row)]))];
    }
}
