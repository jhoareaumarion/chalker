using Chalker.Domain;

namespace Chalker.Web.BodyMap;

/// <summary>
/// The muscle card of a lift (#36), a session (#61), the fatigue (#374) or the volume (#387) of the muscle review: the body
/// map and the worked muscles by level. The map is decorative; <paramref name="Prefix"/> keeps its ids unique;
/// <paramref name="Basis"/> is an optional sentence before the source note. On the sessions list (#102) several cards
/// share a page: <paramref name="Nested"/> drops the card frame and the shared map definitions, which the page writes
/// once, and the heading id takes the prefix. <paramref name="Texts"/> prefixes the resource keys of the title, the level
/// names and the source note. <paramref name="Palette"/> is the colours of the map (empty for the orange of the sessions,
/// "volume" for the blue-green of the volume), <paramref name="Untouched"/> the muscles listed under "Aucun", and
/// <paramref name="SharedDefs"/> that an earlier card of the page already wrote the map definitions.
/// </summary>
public sealed record MuscleCard(MuscleLevels Levels, string Prefix, string? Basis = null, bool Nested = false, string Texts = "Muscles", string Palette = "", IReadOnlyList<string>? Untouched = null, bool SharedDefs = false)
{
    /// <summary>The heading id: unique when the card is nested or is not the muscles of a lift or a session, which share a page with others.</summary>
    public string HeadingId => Nested || Texts != "Muscles" ? $"{Prefix}-muscles-h" : "muscles-h";

    public string Heat(int level) => Palette.Length == 0 ? $"heat-{level}" : $"heat-{Palette}-{level}";
}
