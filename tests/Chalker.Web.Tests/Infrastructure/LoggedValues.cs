using System.Text.RegularExpressions;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>The log lines that state a value, for "no health value is logged" assertions (ADR 0057).</summary>
public static partial class LoggedValues
{
    /// <summary>
    /// The lines that state one of the values as a whole number. GUIDs and request lines are left out, since their digits
    /// occur by chance (#922).
    /// </summary>
    public static List<string> Stating(IEnumerable<string> lines, params string[] values)
    {
        var patterns = values.Select(v => new Regex($@"\b{Regex.Escape(v)}\b")).ToList();
        return lines
            .Where(l => !l.Contains("Chalker.Request", StringComparison.Ordinal))
            .Select(l => Guid().Replace(l, ""))
            .Where(l => patterns.Any(p => p.IsMatch(l)))
            .ToList();
    }

    [GeneratedRegex("[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}")]
    private static partial Regex Guid();
}
