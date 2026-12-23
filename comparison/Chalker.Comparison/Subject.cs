using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Chalker.Comparison;

/// <summary>
/// The cases of one subject, a class of the domain or a few that go together: they become
/// comparison/cases/&lt;name of the class, with dashes&gt;.json. Every subclass is found by itself: there is no list to keep.
/// </summary>
internal abstract partial class Subject
{
    public string Name => Capital().Replace(GetType().Name, "-$1").ToLowerInvariant();

    protected abstract IEnumerable<Case> Cases();

    /// <summary>One case a line, so that a difference shows which case changed.</summary>
    public string Write()
    {
        var text = new StringBuilder("[\n");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var @case in Cases())
        {
            if (!names.Add(@case.Name))
            {
                throw new InvalidOperationException($"{Name}: two cases are named \"{@case.Name}\".");
            }

            text.Append(names.Count > 1 ? ",\n" : "").Append(@case.Write());
        }

        return names.Count == 0 ? throw new InvalidOperationException($"{Name} has no case.") : text.Append("\n]\n").ToString();
    }

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex Capital();
}

/// <summary>
/// One case: what a rule receives, and what it gives. The input is written before the rule runs, so a rule that changes
/// what it receives does not change the case.
/// </summary>
/// <param name="Name">A sentence that says what the case shows, in English.</param>
/// <param name="Input">What the rule receives, usually an anonymous object. A session goes in whole.</param>
/// <param name="Rule">Runs the rule. A tuple is refused: give an anonymous object, whose names the app reads.</param>
internal sealed record Case(string Name, object Input, Func<object?> Rule)
{
    public string Write()
    {
        var ids = new Ids();
        var input = JsonSerializer.Serialize(Input, ids.Options);
        ids.InputIsWritten = true;
        return $$"""{"name":{{JsonSerializer.Serialize(Name, ids.Options)}},"input":{{input}},"expected":{{JsonSerializer.Serialize(Rule(), ids.Options)}}}""";
    }
}
