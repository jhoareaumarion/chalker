using System.Text.Json;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Web.Data;

/// <summary>
/// The other names of the catalogue's movements (<c>seed/movement-aliases.json</c>, embedded): the French and English
/// names a board uses (#427). The owner extends the list by editing the file; there is no screen for it.
/// </summary>
internal sealed class MovementAliases
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    private readonly Dictionary<string, string> _byKey;
    private readonly Dictionary<string, Ambiguous> _ambiguous;

    private MovementAliases(Dictionary<string, string> byKey, Dictionary<string, Ambiguous> ambiguous) => (_byKey, _ambiguous) = (byKey, ambiguous);

    public static MovementAliases None { get; } = new([], []);

    public static MovementAliases Load()
    {
        using var stream = typeof(MovementAliases).Assembly.GetManifestResourceStream("seed/movement-aliases.json")
            ?? throw new InvalidOperationException("seed/movement-aliases.json is not embedded in the build.");
        return Parse(new StreamReader(stream).ReadToEnd());
    }

    public static MovementAliases Parse(string json)
    {
        var file = JsonSerializer.Deserialize<AliasFile>(json, Options)!;
        var single = file.Aliases.Where(a => a.Movement is not null).ToDictionary(a => MovementChoices.SearchKey(a.Alias), a => a.Movement!, StringComparer.Ordinal);
        var several = file.Aliases.Where(a => a.Movements is { Count: > 1 }).ToDictionary(a => MovementChoices.SearchKey(a.Alias), a => new Ambiguous(a.Movements!, a.Context ?? []), StringComparer.Ordinal);
        if (single.Keys.Intersect(several.Keys, StringComparer.Ordinal).Any() || file.Aliases.Any(a => (a.Movement is null) == (a.Movements is null)))
        {
            throw new InvalidDataException("Each alias has either one movement or several, and no name is both.");
        }

        return new(single, several);
    }

    /// <summary>The name of the catalogue movement an alias stands for, or null.</summary>
    public string? Target(string name) => _byKey.GetValueOrDefault(MovementChoices.SearchKey(name));

    /// <summary>The movements an abbreviation with several meanings can stand for, with the words of the workout that point to each, or null.</summary>
    public Ambiguous? Meanings(string name) => _ambiguous.GetValueOrDefault(MovementChoices.SearchKey(name));

    /// <summary>The other names of a catalogue movement, as <see cref="MovementChoices.SearchKey"/> writes them.</summary>
    public IEnumerable<string> KeysOf(string movement) =>
        _byKey.Where(a => a.Value == movement).Select(a => a.Key).Concat(_ambiguous.Where(a => a.Value.Movements.Contains(movement)).Select(a => a.Key));

    public IEnumerable<string> Targets => _byKey.Values.Concat(_ambiguous.Values.SelectMany(a => a.Movements));

    private sealed record AliasFile(List<Entry> Aliases);

    /// <summary>An abbreviation with several meanings (<c>PU</c>): the candidates and, for each, the words (searched as in <see cref="MovementChoices.SearchKey"/>) that make it the one meant.</summary>
    public sealed record Ambiguous(IReadOnlyList<string> Movements, IReadOnlyDictionary<string, List<string>> Context);

    private sealed record Entry(string Alias, string? Movement = null, List<string>? Movements = null, Dictionary<string, List<string>>? Context = null);
}
