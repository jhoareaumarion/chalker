using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>The muscles a session worked (#61, ADR 0014), for its detail and its card on the list (#102).</summary>
internal sealed class SessionMap(MovementCatalogue catalogue)
{
    /// <summary>The combined levels of the parts' movements, or null when none of them has levels.</summary>
    public MuscleLevels? Of(IEnumerable<SessionPart> parts) => SessionMuscles.Combine(parts.Select(MovementsOf));

    /// <summary>The levels of a part's movements: a Force part's lifts, another part's listed movements.</summary>
    private IReadOnlyList<MuscleLevels?> MovementsOf(SessionPart part) => part switch
    {
        // ADR 0017: a Force part's movements are its distinct lifts.
        StrengthPart strength => [.. strength.LiftIds().Select(id => Levels(strength.SetsOf(id)[0].Lift))],
        // A movement counts once in its part even on several lines (ADR 0015).
        // A rest line is not a movement and takes no share (#95).
        _ => [.. part.Movements.OrderBy(m => m.Position).Where(m => !IsRest(m.Movement)).DistinctBy(m => m.MovementId).Select(m => Levels(m.Movement))],
    };

    private bool IsRest(Movement? movement) => movement is { CreatedByAthleteId: null } && catalogue.Find(movement.NameKey)?.IsRest == true;

    /// <summary>Only a seeded movement has levels; one an athlete added has none, even under a seeded name.</summary>
    private MuscleLevels? Levels(Movement? movement) =>
        movement is { CreatedByAthleteId: null } ? catalogue.Find(movement.NameKey)?.Muscles : null;
}
