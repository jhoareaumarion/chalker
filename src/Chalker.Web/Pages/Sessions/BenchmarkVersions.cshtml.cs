using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Step 2 of a session started from a benchmark (#601, ADR 0047, #624): one card per version with the loads of the
/// athlete's « Homme » or « Femme » choice and their best result of that version. Without a choice the page asks first,
/// and « Remplir la séance » is refused until they answer; the answer is kept as their choice, the one Profil shows.
/// Nothing else is saved: the button leads to the ordinary form, filled from the catalogue.
/// </summary>
internal sealed class BenchmarkVersionsModel(ChalkerDbContext db, BenchmarkCatalogue catalogue, PartText partText, IStringLocalizer<Resources.Sessions> text) : PageModel
{
    /// <summary>One version: its text without loads and with each column's, and the athlete's best result of it.</summary>
    public sealed record Card(BenchmarkLevel Level, string Code, string Plain, string Men, string Women, string? Best);

    /// <summary>Plan mode (#647, ADR 0049): <c>plan=1</c> in the address or in the form, carried to the form of the session.</summary>
    public bool Plan => Request.Query["plan"] == "1" || Request.HasFormContentType && Request.Form["plan"] == "1";

    public Benchmark Benchmark { get; private set; } = null!;

    public IReadOnlyList<Card> Cards { get; private set; } = [];

    /// <summary>The athlete's choice, or null while they have not made one.</summary>
    public BenchmarkLoads? Loads { get; private set; }

    /// <summary>The version checked.</summary>
    public BenchmarkLevel Selected { get; private set; }

    /// <summary>The form was sent without a choice of loads.</summary>
    public bool LoadsRefused { get; private set; }

    /// <summary>"For Time · cap 12 min".</summary>
    public string Heading { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(string key, string? version)
    {
        if (catalogue.Find(key) is not { } benchmark)
        {
            return NotFound();
        }

        await Prepare(benchmark, version);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string key, string? version, [FromForm(Name = "BenchmarkLoads")] string? loads)
    {
        if (catalogue.Find(key) is not { } benchmark)
        {
            return NotFound();
        }

        var athlete = await db.Athletes.SingleAsync(a => a.Id == User.AthleteId()!.Value);
        if (athlete.BenchmarkLoads is null)
        {
            if (!BenchmarkLoadsKey.TryParse(loads, out var chosen))
            {
                LoadsRefused = true;
                await Prepare(benchmark, version);
                return Page();
            }

            athlete.ChooseBenchmarkLoads(chosen);
            await db.SaveChangesAsync();
        }

        var level = BenchmarkCatalogue.LevelFromCode(version) ?? BenchmarkLevel.Rx;
        return Redirect(BenchmarkPages.Form(benchmark.Key, level, Plan));
    }

    private async Task Prepare(Benchmark benchmark, string? version)
    {
        Benchmark = benchmark;
        Loads = (await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == User.AthleteId()!.Value)).BenchmarkLoads;
        var attempts = (await BenchmarkAttempt.Of(db)).Where(a => a.Key == benchmark.Key).ToList();
        // The version checked: the one asked for, else the last one done, else Rx.
        Selected = BenchmarkCatalogue.LevelFromCode(version) ?? attempts.LastOrDefault()?.Level ?? BenchmarkLevel.Rx;
        var date = CultureInfo.CurrentCulture;
        Cards = [.. BenchmarkCatalogue.Levels.Select(l =>
        {
            var v = benchmark.Version(l.Level);
            var best = BenchmarkComparison.Best(attempts.Where(a => a.Level == l.Level && partText.Score(a.Part) is not null));
            return new Card(l.Level, l.Code, BenchmarkText.Lines(v, null), BenchmarkText.Lines(v, BenchmarkLoads.Men), BenchmarkText.Lines(v, BenchmarkLoads.Women),
                best is null ? null : text["Bench.Best", partText.Score(best.Part)!, best.On.ToString("d MMM", date)].Value);
        })];
        var rx = benchmark.Version(BenchmarkLevel.Rx);
        var meta = benchmark.Type switch
        {
            PartType.Amrap => Seconds(rx.DurationSeconds!.Value),
            PartType.Emom => $"{rx.IntervalCount} × {Seconds(rx.IntervalSeconds!.Value)}",
            _ => rx.TimeCapSeconds is { } cap ? text["Bench.Cap", Seconds(cap)].Value : "",
        };
        Heading = meta.Length == 0 ? text["Type." + benchmark.Type].Value : $"{text["Type." + benchmark.Type]} · {meta}";
    }

    private string Seconds(int s) => s % 60 == 0 ? text["Bench.Min", s / 60].Value : text["Bench.Sec", s].Value;
}
