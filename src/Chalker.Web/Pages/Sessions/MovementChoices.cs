using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A movement of the catalogue as the session form offers it.</summary>
public sealed record MovementChoice(Guid Id, string Name, bool IsLift, string Group, QuantityUnit? DefaultUnit = null, IReadOnlyList<string>? Implements = null, bool IsRest = false, bool NoUnit = false)
{
    // NoUnit (#476): a seeded movement that is neither a lift nor a rest and has no unit, so its line asks for none.
    // A movement an athlete added has no known unit and keeps the fields.

    /// <summary>A dumbbell or kettlebell movement, whose kg quantity can be a pair (#93).</summary>
    public bool IsBell => Implements is { } i && (i.Contains("dumbbell") || i.Contains("kettlebell"));

    /// <summary>Whether a line of the movement has reps: not a rest, a cardio machine counted in cal (#120), nor a hold timed in s or min.</summary>
    /// <summary>A barbell, dumbbell or kettlebell load is in kg (#173); with a box too, the line also takes its height.</summary>
    public bool LoadInKg => (IsLift || IsBell) && Implements?.Contains("box") != true;

    /// <summary>
    /// What a movement line of the form looks like for this movement: two movements of one kind differ by their
    /// name only, so the script copies one line per kind (ADR 0025).
    /// </summary>
    public string Kind => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"{(IsRest ? 1 : 0)}{(NoUnit ? 1 : 0)}{(TakesReps ? 1 : 0)}{(LoadInKg ? 1 : 0)}{(IsBell ? 1 : 0)}-{DefaultUnit}-{(DefaultUnit is { } unit ? Standards.For(Implements, unit)?.ToString() : null)}-{string.Join('+', Implements?.Order(StringComparer.Ordinal) ?? Enumerable.Empty<string>())}");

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
                var seeded = m.IsSeeded ? catalogue.Find(m.NameKey) : null;
                return new MovementChoice(m.Id, m.Name, m.IsLift, m.IsLift ? "weights" : seeded?.Group ?? Other, seeded?.DefaultUnit ?? (m.IsLift ? QuantityUnit.Kg : null), seeded?.Implements, seeded?.IsRest ?? false, seeded is { DefaultUnit: null, IsRest: false } && !m.IsLift);
            })];
        _byId = All.ToDictionary(m => m.Id);
        Lifts = [.. All.Where(m => m.IsLift)];
    }

    /// <summary>
    /// The same catalogue, where a sample of each kind of line can also be found, under the name <c>{name}</c> that
    /// the script replaces. The samples are in no list.
    /// </summary>
    public (MovementChoices Choices, IReadOnlyList<MovementChoice> Samples) WithSamples()
    {
        var samples = All.Append(Added).DistinctBy(m => m.Kind).Select(m => m with { Id = Guid.CreateVersion7(), Name = "{name}" }).ToList();
        return (new MovementChoices(this, samples), samples);
    }

    /// <summary>What a movement an athlete adds looks like (#62): no lift, no standard, no unit of its own.</summary>
    public static MovementChoice Added { get; } = new(Guid.Empty, "", false, "other");

    private MovementChoices(MovementChoices real, IReadOnlyList<MovementChoice> samples)
    {
        All = real.All;
        Lifts = real.Lifts;
        _byId = All.Concat(samples).ToDictionary(m => m.Id);
    }

    public IReadOnlyList<MovementChoice> All { get; }

    public IReadOnlyList<MovementChoice> Lifts { get; }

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
    /// key to the page, and movement-picker.js folds what is typed the same way (#83).
    /// </summary>
    public static string SearchKey(string text) =>
        string.Concat(text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => c != '-' && !char.IsWhiteSpace(c) && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant();
}

/// <summary>Finds the catalogue movement a name written on a board stands for (#427): its own name, then an alias, with or without a plural.</summary>
internal static class MovementMatcher
{
    public static MovementChoice? Find(string name, MovementChoices choices, Chalker.Web.Data.MovementAliases aliases)
    {
        foreach (var candidate in Candidates(name))
        {
            if (choices.All.FirstOrDefault(m => MovementChoices.SearchKey(m.Name) == MovementChoices.SearchKey(candidate)) is { } own)
            {
                return own;
            }

            if (aliases.Target(candidate) is { } target
                && choices.All.FirstOrDefault(m => MovementChoices.SearchKey(m.Name) == MovementChoices.SearchKey(target)) is { } aliased)
            {
                return aliased;
            }
        }

        return null;
    }

    /// <summary>
    /// The movement a name stands for, or the movements it may stand for (#432). An abbreviation with several meanings
    /// is resolved by the words of <paramref name="context"/> (the block's text and movements) when exactly one meaning
    /// has a word in it; otherwise every meaning is offered and none is chosen.
    /// </summary>
    public static (MovementChoice? Choice, IReadOnlyList<MovementChoice> Options) Resolve(string name, string context, MovementChoices choices, Chalker.Web.Data.MovementAliases aliases)
    {
        if (Find(name, choices, aliases) is { } found)
        {
            return (found, []);
        }

        if (aliases.Meanings(name) is not { } meanings)
        {
            return (null, []);
        }

        var options = meanings.Movements.Select(n => choices.All.FirstOrDefault(m => MovementChoices.SearchKey(m.Name) == MovementChoices.SearchKey(n))).OfType<MovementChoice>().ToList();
        var text = MovementChoices.SearchKey(context);
        var hits = options.Where(o => meanings.Context.GetValueOrDefault(o.Name)?.Any(w => text.Contains(MovementChoices.SearchKey(w), StringComparison.Ordinal)) == true).ToList();
        return hits.Count == 1 ? (hits[0], []) : (null, options);
    }

    private static IEnumerable<string> Candidates(string name)
    {
        var trimmed = name.Trim();
        yield return trimmed;
        if (trimmed.Length > 3 && (trimmed[^1] is 's' or 'S'))
        {
            yield return trimmed[..^1];
        }
    }
}
