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
    public IReadOnlyDictionary<string, decimal> Scores(IEnumerable<SessionPart> parts, DateOnly performedOn) =>
        SessionMuscles.Scores(parts, id => Seeded(id)?.Muscles, id => Seeded(id)?.IsRest == true, EffortOn(performedOn), _withWarmups);

    /// <summary>What each movement of a session of this date gave to the muscles it worked, for the muscle review (#400).</summary>
    public IReadOnlyList<MovementWork> Work(IEnumerable<SessionPart> parts, DateOnly performedOn) =>
        SessionMuscles.Work(parts, id => Seeded(id)?.Muscles, id => Seeded(id)?.IsRest == true, EffortOn(performedOn), _withWarmups);

    /// <summary>The name of a movement, as entered.</summary>
    public string NameOf(Guid movementId) => _movements[movementId].Name;

    /// <summary>The levels of a seeded movement; null for one an athlete added.</summary>
    public MuscleLevels? LevelsOf(Guid movementId) => Seeded(movementId)?.Muscles;

    private Func<Guid, int?, decimal?, decimal> EffortOn(DateOnly performedOn)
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

        return (id, reps, loadKg) =>
            SetEffort.Factor(reps is { } r && loadKg is { } load && _movements[id].IsLift && Max(id) is { } max
                ? SetEffort.RepsInReserve(r, load, max)
                : null);
    }

    /// <summary>
    /// Only a movement the seed holds has levels; one an athlete added has none, even under a seeded name, until the
    /// seed completes it (ADR 0040).
    /// </summary>
    private SeedMovement? Seeded(Guid id) =>
        _movements.TryGetValue(id, out var movement) && movement.IsSeeded ? _catalogue.Find(movement.NameKey) : null;
}
