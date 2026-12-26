using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Marks a part of one of my done sessions as an attempt of a version of a benchmark of its type, or clears the mark
/// (#602, ADR 0047). The post names the session, the part's position and the session's version (ADR 0025): parts keep no
/// identity across edits. A plan, a position without an AMRAP, For Time or EMOM part, or another athlete's session is
/// not found (ADR 0005); a benchmark or version that does not exist, or of another type, is a bad request.
/// </summary>
[Changes]
internal sealed class MarkBenchmarkModel(ChalkerDbContext db, TimeProvider time, BenchmarkCatalogue catalogue, PartText partText, IStringLocalizer<Resources.Common> common, IStringLocalizer<Resources.Sessions> text) : PageModel
{
    /// <summary>The key of the benchmark chosen, with <see cref="Level"/>.</summary>
    [BindProperty(Name = "benchmark")]
    public string? Key { get; set; }

    /// <summary>The code of the version chosen: rx, scaled or beginner.</summary>
    [BindProperty(Name = "level")]
    public string? Level { get; set; } = "rx";

    /// <summary>The state of the session the form was made from.</summary>
    [BindProperty]
    public string? Version { get; set; }

    public Session Session { get; private set; } = null!;

    public SessionPart Part { get; private set; } = null!;

    /// <summary>"sam. 12 déc.": the part and the session it belongs to.</summary>
    public string Heading { get; private set; } = "";

    /// <summary>The benchmarks of the part's type, each with its Rx version in short.</summary>
    public IReadOnlyList<(Benchmark Benchmark, string Summary)> Choices { get; private set; } = [];

    /// <summary>The session's page.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    /// <summary>What to say when the session changed since.</summary>
    public string? Conflict { get; private set; }

    /// <summary>The conflict was met while unmarking: the page only offers to do it again.</summary>
    public bool Unmarking { get; private set; }

    /// <summary>The form was sent without a benchmark.</summary>
    public bool Missing { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, int position)
    {
        if (!await Find(id, position))
        {
            return NotFound();
        }

        Version = EntryVersion.Of(Session.UpdatedAt);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, int position)
    {
        if (!await Find(id, position))
        {
            return NotFound();
        }

        if (Stale())
        {
            return Refused();
        }

        if (string.IsNullOrEmpty(Key))
        {
            Missing = true;
            return Page();
        }

        if (catalogue.Find(Key) is not { } benchmark || BenchmarkCatalogue.LevelFromCode(Level) is not { } level || !benchmark.Fits(Part))
        {
            return BadRequest();
        }

        Session.MarkPart(position, benchmark, level, time.GetUtcNow());
        await db.SaveChangesAsync();
        TempData["BenchmarkMarked"] = partText.BenchmarkName(benchmark, benchmark.Version(level));
        return Redirect(IndexModel.PageUrl(Session.Id));
    }

    public async Task<IActionResult> OnPostUnmarkAsync(Guid id, int position)
    {
        if (!await Find(id, position))
        {
            return NotFound();
        }

        if (Stale())
        {
            Unmarking = true;
            return Refused();
        }

        Session.MarkPart(position, null, default, time.GetUtcNow());
        await db.SaveChangesAsync();
        return Redirect(IndexModel.PageUrl(Session.Id));
    }

    private bool Stale() => EntryVersion.Changed(Version, Session.UpdatedAt);

    private IActionResult Refused()
    {
        (Conflict, Version) = (common["Conflict.Saved", SessionSummary.Of(Session, common, partText)], EntryVersion.Of(Session.UpdatedAt));
        return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : Page();
    }

    private async Task<bool> Find(Guid id, int position)
    {
        var session = await db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id && !s.IsPlanned);
        if (session?.Parts.FirstOrDefault(p => p.Position == position) is not { } part || part is not (AmrapPart { HasBuyIn: false } or ForTimePart { BlockRounds: null } or EmomPart { InTurn: false }))
        {
            return false;
        }

        (Session, Part) = (session, part);
        BackUrl = IndexModel.PageUrl(session.Id);
        var type = part switch { AmrapPart => PartType.Amrap, EmomPart => PartType.Emom, _ => PartType.ForTime };
        Choices = [.. catalogue.All.Where(b => b.Type == type).Select(b => (b, BenchmarkText.Summary(b, b.Version(BenchmarkLevel.Rx), null, text)))];
        Heading = text["Mark.For", text["Type." + type], session.PerformedOn.ToString(text["Mark.Date"], System.Globalization.CultureInfo.CurrentCulture)].Value;
        return true;
    }
}
