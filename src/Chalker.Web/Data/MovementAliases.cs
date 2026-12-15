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

    private MovementAliases(Dictionary<string, string> byKey) => _byKey = byKey;

    public static MovementAliases None { get; } = new([]);

    public static MovementAliases Load()
    {
        using var stream = typeof(MovementAliases).Assembly.GetManifestResourceStream("seed/movement-aliases.json")
            ?? throw new InvalidOperationException("seed/movement-aliases.json is not embedded in the build.");
        return Parse(new StreamReader(stream).ReadToEnd());
    }

    public static MovementAliases Parse(string json)
    {
        var file = JsonSerializer.Deserialize<AliasFile>(json, Options)!;
        return new(file.Aliases.ToDictionary(a => MovementChoices.SearchKey(a.Alias), a => a.Movement, StringComparer.Ordinal));
    }

    /// <summary>The name of the catalogue movement an alias stands for, or null.</summary>
    public string? Target(string name) => _byKey.GetValueOrDefault(MovementChoices.SearchKey(name));

    public IEnumerable<string> Targets => _byKey.Values;

    private sealed record AliasFile(List<Entry> Aliases);

    private sealed record Entry(string Alias, string Movement);
}
