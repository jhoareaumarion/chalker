using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A movement of the catalogue as the session form offers it.</summary>
public sealed record MovementChoice(Guid Id, string Name, bool IsLift, string Group, QuantityUnit? DefaultUnit = null, IReadOnlyList<string>? Implements = null, bool IsRest = false)
{
    /// <summary>A dumbbell or kettlebell movement, whose kg quantity can be a pair (#93).</summary>
    public bool IsBell => Implements is { } i && (i.Contains("dumbbell") || i.Contains("kettlebell"));

    /// <summary>Whether a line of the movement has reps: not a rest, a cardio machine counted in cal (#120), nor a hold timed in s or min.</summary>
    /// <summary>A barbell, dumbbell or kettlebell load is in kg (#173); with a box too, the line also takes its height.</summary>
    public bool LoadInKg => (IsLift || IsBell) && Implements?.Contains("box") != true;

    public bool TakesReps => !IsRest && DefaultUnit is not (QuantityUnit.Cal or QuantityUnit.Second or QuantityUnit.Minute);
}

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
            .Select(m =>
            {
                var seeded = m.CreatedByAthleteId is null ? catalogue.Find(m.NameKey) : null;
                return new MovementChoice(m.Id, m.Name, m.IsLift, m.IsLift ? "weights" : seeded?.Group ?? Other, seeded?.DefaultUnit ?? (m.IsLift ? QuantityUnit.Kg : null), seeded?.Implements, seeded?.IsRest ?? false);
            })];
        _byId = All.ToDictionary(m => m.Id);
        Lifts = [.. All.Where(m => m.IsLift)];
    }

    public IReadOnlyList<MovementChoice> All { get; }

    public IReadOnlyList<MovementChoice> Lifts { get; }

    public IReadOnlySet<Guid> Ids => _byId.Keys.ToHashSet();

    public MovementChoice? Find(string? id) => Guid.TryParse(id, out var guid) ? _byId.GetValueOrDefault(guid) : null;

    /// <summary>The movements whose name contains the search, ignoring case, accents, hyphens and spaces (#60, #83), by group, empty groups left out.</summary>
    public IReadOnlyList<(string Group, IReadOnlyList<MovementChoice> Movements)> Search(string? query)
    {
        var key = SearchKey(query ?? "");
        return [.. GroupOrder
            .Select(g => (g, (IReadOnlyList<MovementChoice>)[.. All.Where(m => m.Group == g && SearchKey(m.Name).Contains(key, StringComparison.Ordinal))]))
            .Where(g => g.Item2.Count > 0)];
    }

    /// <summary>
    /// A text as the search compares it: lower case, without accents, hyphens or spaces. The picker sends each name's
    /// key to the page, and chalker.js folds what is typed the same way (#83).
    /// </summary>
    public static string SearchKey(string text) =>
        string.Concat(text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => c != '-' && !char.IsWhiteSpace(c) && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant();
}
