using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// « PR trouvés » (#545, ADR 0045): the Force sets of sessions saved before the automatic PRs that would have been
/// recorded, to add all at once, one by one, or to ignore. Only the athlete's own sessions are read (ADR 0005).
/// </summary>
[Changes]
internal sealed class OffersModel(ChalkerDbContext db, TimeProvider time) : PageModel
{
    public sealed record Line(AutomaticPrs.Offer Offer, string LiftName, string SessionUrl);

    public IReadOnlyList<Line> Lines { get; private set; } = [];

    public async Task OnGetAsync() => await Load();

    public async Task<IActionResult> OnPostAddAsync(Guid set)
    {
        var (sessions, records, lifts) = await Read();
        if (AutomaticPrs.Offers(sessions, records, lifts).FirstOrDefault(o => o.Set.Id == set) is { } offer
            && AutomaticPrs.Create(offer.Session, offer.Set, time.GetUtcNow()) is { } record)
        {
            db.RepMaxRecords.Add(record);
            await db.SaveChangesAsync();
        }

        return Back();
    }

    public async Task<IActionResult> OnPostAddAllAsync()
    {
        var (sessions, records, lifts) = await Read();
        var now = time.GetUtcNow();
        // Oldest first: a record added is the PR the next sessions are compared with.
        foreach (var session in sessions.Where(s => !s.IsPlanned).OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt))
        {
            foreach (var offer in AutomaticPrs.OffersOf(session, records, lifts).ToList())
            {
                if (AutomaticPrs.Create(session, offer.Set, now) is { } record)
                {
                    records.Add(record);
                    db.RepMaxRecords.Add(record);
                }
            }
        }

        await db.SaveChangesAsync();
        return Back();
    }

    public async Task<IActionResult> OnPostDeclineAsync(Guid set)
    {
        var (sessions, records, lifts) = await Read();
        if (AutomaticPrs.Offers(sessions, records, lifts).FirstOrDefault(o => o.Set.Id == set) is { } offer)
        {
            offer.Set.Decline();
            await db.SaveChangesAsync();
        }

        return Back();
    }

    /// <summary>The offers still open, newest session first; the board says how many.</summary>
    public static async Task<int> Count(ChalkerDbContext db)
    {
        var (sessions, records, lifts) = await Read(db, tracked: false);
        return AutomaticPrs.Offers(sessions, records, lifts).Count;
    }

    private RedirectResult Back() => Redirect("/records/offers");

    private async Task Load()
    {
        var (sessions, records, liftIds) = await Read();
        var offers = AutomaticPrs.Offers(sessions, records, liftIds).OrderByDescending(o => o.Session.PerformedOn).ThenByDescending(o => o.Session.PerformedAt).ThenBy(o => o.Set.Order).ToList();
        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToDictionaryAsync(m => m.Id, m => m.Name);
        var lines = new List<Line>();
        foreach (var offer in offers)
        {
            lines.Add(new(offer, lifts.GetValueOrDefault(offer.Set.MovementId) ?? "", await Sessions.IndexModel.CardUrl(db, offer.Session)));
        }

        Lines = lines;
    }

    private Task<(List<Session> Sessions, List<RepMaxRecord> Records, HashSet<Guid> Lifts)> Read() => Read(db, tracked: true);

    private static async Task<(List<Session> Sessions, List<RepMaxRecord> Records, HashSet<Guid> Lifts)> Read(ChalkerDbContext db, bool tracked)
    {
        var sessions = db.Sessions.Where(s => !s.IsPlanned && s.Parts.Any(p => p is StrengthPart || p is AccessoryPart))
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets);
        var records = db.RepMaxRecords.AsQueryable();
        return (await (tracked ? sessions : sessions.AsNoTracking()).AsSplitQuery().ToListAsync(),
            await (tracked ? records : records.AsNoTracking()).ToListAsync(),
            (await db.Movements.AsNoTracking().Where(m => m.IsLift).Select(m => m.Id).ToListAsync()).ToHashSet());
    }
}
