using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One of my sessions with its parts in order (#26), with their movements (#60). Another athlete's session is not found (ADR 0005).</summary>
internal sealed class DetailModel(ChalkerDbContext db, MovementCatalogue catalogue, ChalkerSettings settings) : PageModel
{
    public Session Session { get; private set; } = null!;

    public IReadOnlyList<SessionPart> Parts { get; private set; } = [];

    /// <summary>
    /// The 1RM of each lift of the session on its date (#142, ADR 0020), from the athlete's own records
    /// (ADR 0005). A lift without one is missing.
    /// </summary>
    public IReadOnlyDictionary<Guid, OneRepMax> Maxes { get; private set; } = new Dictionary<Guid, OneRepMax>();

    /// <summary>The names of the lifts a 1RM can come from, by id, for the source of a converted estimate.</summary>
    public IReadOnlyDictionary<Guid, string> LiftNames { get; private set; } = new Dictionary<Guid, string>();

    /// <summary>The muscles the session worked (#61, ADR 0020), or null when no muscle reaches a level.</summary>
    public MuscleLevels? Muscles { get; private set; }

    public LiftMaxView MaxView(OneRepMax max) =>
        new(max, max.Converted ? LiftNames.GetValueOrDefault(max.Record.MovementId, "") : "");

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var session = await db.Sessions.AsNoTracking()
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery()
            .SingleOrDefaultAsync(s => s.Id == id);
        if (session is null)
        {
            return NotFound();
        }

        Session = session;
        Parts = [.. session.Parts.OrderBy(p => p.Position)];
        Muscles = (await SessionMap.Load(db, catalogue, settings.WarmupEnabled)).Of(Parts, session.PerformedOn);
        await LoadMaxesAsync(session.PerformedOn);
        return Page();
    }

    private async Task LoadMaxesAsync(DateOnly asOf)
    {
        var liftIds = Parts.OfType<StrengthPart>().SelectMany(p => p.LiftIds())
            .Concat(Parts.SelectMany(p => p.Movements).Where(m => m.Movement is { IsLift: true }).Select(m => m.MovementId))
            .Distinct().ToList();
        if (liftIds.Count == 0)
        {
            return;
        }

        var records = await db.RepMaxRecords.AsNoTracking().Where(r => r.PerformedOn <= asOf).ToListAsync();
        if (records.Count == 0)
        {
            return;
        }

        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var byId = lifts.ToDictionary(m => m.Id);
        var maxes = new Dictionary<Guid, OneRepMax>();
        foreach (var id in liftIds.Where(byId.ContainsKey))
        {
            if (OneRepMaxes.Of(id, records, catalogue.RatiosFor(byId[id], lifts), asOf) is { } max)
            {
                maxes[id] = max;
            }
        }

        Maxes = maxes;
        LiftNames = lifts.ToDictionary(m => m.Id, m => m.Name);
    }
}
