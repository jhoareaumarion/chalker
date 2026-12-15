using System.Text.Json;
using System.Text.RegularExpressions;

namespace Chalker.Web.Data;

/// <summary>
/// The rules that reduce a movement name read from a board to the movement alone (#489): <c>seed/board-name-rules.json</c>,
/// embedded and validated at load like the aliases. The file grows with every board photographed: see
/// <c>docs/how-to/amend-the-board-name-filter.md</c>. Patterns are regular expressions, matched ignoring case.
/// </summary>
internal sealed partial class BoardNameRules
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    private readonly Regex[] _leading;
    private readonly Regex[] _remove;
    private readonly bool _trailingParentheses;

    private BoardNameRules(Regex[] leading, Regex[] remove, bool trailingParentheses) => (_leading, _remove, _trailingParentheses) = (leading, remove, trailingParentheses);

    public static BoardNameRules None { get; } = new([], [], false);

    public static BoardNameRules Load()
    {
        using var stream = typeof(BoardNameRules).Assembly.GetManifestResourceStream("seed/board-name-rules.json")
            ?? throw new InvalidOperationException("seed/board-name-rules.json is not embedded in the build.");
        return Parse(new StreamReader(stream).ReadToEnd());
    }

    /// <summary>Reads the rules; throws <see cref="InvalidDataException"/> when a pattern is empty, does not compile or can match nothing at all.</summary>
    public static BoardNameRules Parse(string json)
    {
        var file = JsonSerializer.Deserialize<RulesFile>(json, Options)!;
        return new(Compile(file.LeadingPatterns, "^\\s*(?:", ")\\s*"), Compile(file.RemovePatterns, "(?:", ")"), file.TrailingParentheses);
    }

    private static Regex[] Compile(List<string> patterns, string before, string after) =>
        [.. patterns.Select(p =>
        {
            if (string.IsNullOrWhiteSpace(p))
            {
                throw new InvalidDataException("A board name rule is empty.");
            }

            try
            {
                var regex = new Regex(before + p + after, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                return regex.IsMatch("") ? throw new InvalidDataException($"The board name rule '{p}' matches the empty text.") : regex;
            }
            catch (ArgumentException e)
            {
                throw new InvalidDataException($"The board name rule '{p}' is not a valid pattern.", e);
            }
        })];

    /// <summary>The movement alone: without the leading words ("Max", "Min 2)"), the quantities and loads, or a trailing part in parentheses ("(gauche)").</summary>
    public string Clean(string name)
    {
        var text = name.Trim();
        if (_trailingParentheses)
        {
            text = TrailingParentheses().Replace(text, "");
        }

        // A leading word can follow another ("Min 1) Max ..."): repeat until none matches.
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in _leading)
            {
                var stripped = rule.Replace(text, "", 1);
                if (stripped.Length != text.Length)
                {
                    (text, changed) = (stripped, true);
                }
            }
        }

        foreach (var rule in _remove)
        {
            text = rule.Replace(text, " ");
        }

        return Spaces().Replace(text, " ").Trim(' ', '/', '+', '-', ',', ';', ':', '*', '.');
    }

    [GeneratedRegex(@"\s*\([^()]*\)\s*$")]
    private static partial Regex TrailingParentheses();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    private sealed record RulesFile(List<string> LeadingPatterns, List<string> RemovePatterns, bool TrailingParentheses);
}
