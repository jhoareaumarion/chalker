using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The muscles a session worked (#61, ADR 0020), for its card on the list (#102). Loaded once per
/// page: the movements, and the signed-in athlete's records, which estimate the effort of a set.
/// </summary>
internal sealed class SessionMap
{
    private readonly MovementCatalogue _catalogue;
    private readonly Dictionary<Guid, Movement> _movements;
    private readonly List<RepMaxRecord> _records;
    private readonly bool _withWarmups;

    private SessionMap(MovementCatalogue catalogue, List<Movement> movements, List<RepMaxRecord> records, bool withWarmups)
    {
        _withWarmups = withWarmups;
        _catalogue = catalogue;
        _movements = movements.ToDictionary(m => m.Id);
        _records = records;
    }

    /// <summary>
    /// The records are the athlete's own: the query filter sees to it (ADR 0005). With <paramref name="withWarmups"/>
    /// false (the warm-up feature off, ADR 0022), warm-up flags are ignored and every set counts.
    /// </summary>
    public static async Task<SessionMap> Load(ChalkerDbContext db, MovementCatalogue catalogue, bool withWarmups) =>
        new(catalogue, await db.Movements.AsNoTracking().ToListAsync(), await db.RepMaxRecords.AsNoTracking().ToListAsync(), withWarmups);

    /// <summary>The levels of a session of this date, or null when no muscle reaches one.</summary>
    public MuscleLevels? Of(IEnumerable<SessionPart> parts, DateOnly performedOn) =>
        SessionMuscles.Levels(Scores(parts, performedOn), SessionMuscles.Thresholds);

    /// <summary>The score of each muscle a session of this date worked, for a sum over several sessions (#374).</summary>
    public IReadOnlyDictionary<string, decimal> Scores(IEnumerable<SessionPart> parts, DateOnly performedOn)
    {
        var lifts = _movements.Values.Where(m => m.IsLift).ToList();
        var maxes = new Dictionary<Guid, OneRepMax?>();

        // Only records up to the session's date count, so a later one does not change an old session.
        OneRepMax? Max(Guid liftId)
        {
            if (!maxes.TryGetValue(liftId, out var max))
            {
                maxes[liftId] = max = OneRepMaxes.Of(liftId, _records, _catalogue.RatiosFor(_movements[liftId], lifts), performedOn);
            }

            return max;
        }

        decimal Effort(Guid id, int? reps, decimal? loadKg) =>
            SetEffort.Factor(reps is { } r && loadKg is { } load && _movements[id].IsLift && Max(id) is { } max
                ? SetEffort.RepsInReserve(r, load, max)
                : null);

        return SessionMuscles.Scores(parts, id => Seeded(id)?.Muscles, id => Seeded(id)?.IsRest == true, Effort, _withWarmups);
    }

    /// <summary>Only a seeded movement has levels; one an athlete added has none, even under a seeded name.</summary>
    private SeedMovement? Seeded(Guid id) =>
        _movements.TryGetValue(id, out var movement) && movement.CreatedByAthleteId is null ? _catalogue.Find(movement.NameKey) : null;
}
