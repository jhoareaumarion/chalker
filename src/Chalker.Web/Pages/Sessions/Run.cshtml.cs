using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A planned session done step by step (#265, ADR 0032): every step is rendered, and /assets/run.js shows one at a
/// time. Another athlete's session is not found (ADR 0005). A done session, or one of a later day, is not run.
/// </summary>
internal sealed class RunModel(ChalkerDbContext db, Clock clock, TimeProvider time, CurrentAthlete athlete) : PageModel
{
    /// <summary>A part with its steps and the letter it goes by in the row of parts; null for a warm-up.</summary>
    public sealed record Block(SessionPart Part, char? Letter, IReadOnlyList<RunStep> Steps);

    /// <summary>One done step as the script posts it: numbers with a point, whatever the culture.</summary>
    public sealed class StepResult
    {
        public int Step { get; set; }

        public string? Reps { get; set; }

        public string? Load { get; set; }
    }

    public Session Session { get; private set; } = null!;

    /// <summary>Why the last validation saved nothing: the key of a resource.</summary>
    public string? Problem { get; private set; }

    public IReadOnlyList<Block> Blocks { get; private set; } = [];

    public string BackUrl { get; private set; } = "/sessions";

    /// <summary>The athlete's get-ready countdown (#267).</summary>
    public short Countdown { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, string? problem = null)
    {
        if (await Find(id, tracked: false) is not { } session)
        {
            return NotFound();
        }

        BackUrl = await IndexModel.CardUrl(db, session);
        if (!await Runnable(session))
        {
            return Redirect(BackUrl);
        }

        Problem = problem is "changed" or "empty" ? problem : null;
        Countdown = await db.Athletes.Where(a => a.Id == athlete.Id).Select(a => a.CountdownSeconds).SingleAsync();
        Show(session);
        return Page();
    }

    /// <summary>Saves what was done (#266).</summary>
    public async Task<IActionResult> OnPostAsync(Guid id, long version, long? startedAt, List<StepResult> results)
    {
        if (await Find(id, tracked: true) is not { } session)
        {
            return NotFound();
        }

        if (!await Runnable(session))
        {
            return Redirect(await IndexModel.CardUrl(db, session));
        }

        // The steps posted are those of the plan as it was when the run began.
        if (version != session.UpdatedAt.UtcTicks)
        {
            return RedirectToPage(new { id, problem = "changed" });
        }

        var done = results.DistinctBy(r => r.Step).ToDictionary(r => r.Step, r => new RunResult(
            int.TryParse(r.Reps, NumberStyles.None, CultureInfo.InvariantCulture, out var reps) ? reps : null,
            decimal.TryParse(r.Load, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var load) ? load : null));
        // Dated when the run started, in the athlete's zone, never in the future.
        var now = time.GetUtcNow();
        var started = startedAt is { } ms && ms > 0 && ms <= now.ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : now;
        if (!SessionRun.Finish(session, done, (await clock.ToLocal(started)).DateTime, now))
        {
            return RedirectToPage(new { id, problem = "empty" });
        }

        await db.SaveChangesAsync();
        return Redirect(await IndexModel.CardUrl(db, session));
    }

    private async Task<bool> Runnable(Session session) => session.IsPlanned && session.PerformedOn <= await clock.Today();

    private Task<Session?> Find(Guid id, bool tracked)
    {
        var sessions = db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery();
        return (tracked ? sessions : sessions.AsNoTracking()).SingleOrDefaultAsync(s => s.Id == id);
    }

    private void Show(Session session)
    {
        Session = session;
        var letter = 'A';
        Blocks = [.. SessionRun.Steps(session).GroupBy(s => s.Part).Select(g => new Block(g.Key, g.Key.IsWarmup ? null : letter++, [.. g]))];
    }
}
