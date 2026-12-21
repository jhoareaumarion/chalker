using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The 1RM of each lift of a session on its date (#142, ADR 0020), from the athlete's own records (ADR 0005).
/// Loaded once for the whole list.
/// </summary>
internal sealed class SessionMaxes(IReadOnlyList<RepMaxRecord> records, IReadOnlyList<Movement> lifts, MovementCatalogue catalogue)
{
    private readonly Dictionary<Guid, Movement> _byId = lifts.ToDictionary(m => m.Id);

    public static async Task<SessionMaxes> Load(ChalkerDbContext db, MovementCatalogue catalogue)
    {
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        List<Movement> lifts = records.Count == 0 ? [] : await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        return new(records, lifts, catalogue);
    }

    /// <summary>The sets of the session marked « PR » (#545).</summary>
    public IReadOnlySet<Guid> PrSets(Session session) => AutomaticPrs.Marked(session, records, _byId.Keys.ToHashSet());

    /// <summary>The 1RM of every lift on that date, as the steps of a Force part show them (#745); a lift without one is missing.</summary>
    public IReadOnlyDictionary<Guid, LiftMaxView> OfAll(DateOnly asOf)
    {
        var maxes = new Dictionary<Guid, LiftMaxView>();
        foreach (var id in _byId.Keys)
        {
            if (OneRepMaxes.Of(id, records, catalogue.RatiosFor(_byId[id], lifts), asOf) is { } max)
            {
                maxes[id] = new(max, "");
            }
        }

        return maxes;
    }

    /// <summary>By lift id; a lift without a 1RM on that date is missing.</summary>
    public IReadOnlyDictionary<Guid, LiftMaxView> Of(IReadOnlyList<SessionPart> parts, DateOnly asOf)
    {
        var liftIds = parts.OfType<StrengthPart>().SelectMany(p => p.LiftIds())
            .Concat(parts.SelectMany(p => p.Movements).Where(m => m.Movement is { IsLift: true }).Select(m => m.MovementId))
            .Distinct();
        var maxes = new Dictionary<Guid, LiftMaxView>();
        foreach (var id in liftIds.Where(_byId.ContainsKey))
        {
            if (OneRepMaxes.Of(id, records, catalogue.RatiosFor(_byId[id], lifts), asOf) is { } max)
            {
                maxes[id] = new(max, max.Converted ? _byId.GetValueOrDefault(max.Record.MovementId)?.Name ?? "" : "");
            }
        }

        return maxes;
    }
}
