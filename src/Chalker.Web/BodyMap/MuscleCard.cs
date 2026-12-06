using Chalker.Domain;

namespace Chalker.Web.BodyMap;

/// <summary>
/// The muscle card of a lift (#36) or a session (#61): the body map and the worked muscles by level. The map is
/// decorative; <paramref name="Prefix"/> keeps its ids unique; <paramref name="Basis"/> is an optional sentence
/// before the source note.
/// </summary>
public sealed record MuscleCard(MuscleLevels Levels, string Prefix, string? Basis = null);
