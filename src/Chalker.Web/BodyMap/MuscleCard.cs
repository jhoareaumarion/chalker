using Chalker.Domain;

namespace Chalker.Web.BodyMap;

/// <summary>
/// The muscle card of a lift (#36), a session (#61) or the fatigue of the home page (#374): the body map and the worked muscles by level. The map is
/// decorative; <paramref name="Prefix"/> keeps its ids unique; <paramref name="Basis"/> is an optional sentence
/// before the source note. On the sessions list (#102) several cards share a page: <paramref name="Nested"/> drops
/// the card frame and the shared map definitions, which the page writes once, and the heading id takes the prefix.
/// <paramref name="Texts"/> prefixes the resource keys of the title, the level names and the source note.
/// </summary>
public sealed record MuscleCard(MuscleLevels Levels, string Prefix, string? Basis = null, bool Nested = false, string Texts = "Muscles")
{
    public string HeadingId => Nested ? $"{Prefix}-muscles-h" : "muscles-h";
}
