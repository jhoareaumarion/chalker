using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A movement of the catalogue as the session form offers it.</summary>
public sealed record MovementChoice(Guid Id, string Name, bool IsLift, string Group);

/// <summary>
/// The whole movement catalogue for the session form (#43, #60, ADR 0013): the lifts of a Strength part, and the
/// movement picker of the other scored parts, in the box's groups.
/// </summary>
public sealed class MovementChoices
{
    /// <summary>The picker's groups in display order: the seed file's groups, then the movements athletes added.</summary>
    public static readonly IReadOnlyList<string> GroupOrder = [.. MovementCatalogue.Groups, Other];

    public const string Other = "other";

    private readonly Dictionary<Guid, MovementChoice> _byId;

    /// <summary>
    /// Every lift is in "weights", seeded or added (#60); another seeded movement is in its seed group; a movement
    /// an athlete added, or one no longer in the file, is in "other". Within a group, by name.
    /// </summary>
    public MovementChoices(IEnumerable<Movement> movements, MovementCatalogue catalogue)
    {
        All = [.. movements
            .OrderBy(m => m.NameKey, StringComparer.Ordinal)
            .Select(m => new MovementChoice(m.Id, m.Name, m.IsLift, m.IsLift ? "weights" : (m.CreatedByAthleteId is null ? catalogue.Find(m.NameKey)?.Group : null) ?? Other))];
        _byId = All.ToDictionary(m => m.Id);
        Lifts = [.. All.Where(m => m.IsLift)];
    }

    public IReadOnlyList<MovementChoice> All { get; }

    public IReadOnlyList<MovementChoice> Lifts { get; }

    public IReadOnlySet<Guid> Ids => _byId.Keys.ToHashSet();

    public MovementChoice? Find(string? id) => Guid.TryParse(id, out var guid) ? _byId.GetValueOrDefault(guid) : null;

    /// <summary>The movements whose name contains the search, ignoring case, hyphens and spaces (#60), by group, empty groups left out.</summary>
    public IReadOnlyList<(string Group, IReadOnlyList<MovementChoice> Movements)> Search(string? query)
    {
        var key = Normalize(query ?? "");
        return [.. GroupOrder
            .Select(g => (g, (IReadOnlyList<MovementChoice>)[.. All.Where(m => m.Group == g && Normalize(m.Name).Contains(key, StringComparison.Ordinal))]))
            .Where(g => g.Item2.Count > 0)];
    }

    private static string Normalize(string text) =>
        string.Concat(text.Where(c => c != '-' && !char.IsWhiteSpace(c))).ToLowerInvariant();
}
