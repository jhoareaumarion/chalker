using System.Diagnostics;
using System.Globalization;

namespace Chalker.Web.Operations;

/// <summary>The report of a bug as an issue of the feedback repository, whether it comes from the site or from the app (#180, #1134, ADR 0024).</summary>
internal static class BugReports
{
    public const int TitleMaxLength = 100;
    public const int DescriptionMaxLength = 4000;
    private const int MetadataMaxLength = 300;
    private static readonly string[] Labels = ["bug"];

    public static string Title(string? title) => (title ?? "").ReplaceLineEndings(" ").Trim();

    /// <summary>A textarea posts CRLF, and the browser counts a line break as one character.</summary>
    public static string Description(string? description) => (description ?? "").ReplaceLineEndings("\n").Trim();

    public static bool IsTitleRefused(string title) => title.Length is 0 or > TitleMaxLength;

    public static bool IsDescriptionRefused(string description) => description.Length is 0 or > DescriptionMaxLength;

    public static string SentAt(TimeProvider time) =>
        time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    public static string TraceId(HttpContext context) => Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

    /// <summary>False when GitHub refused or could not be reached.</summary>
    /// <param name="reporter">Shown as a code span, so that GitHub shows an address and no mention.</param>
    /// <param name="metadata">Shown in a code block: one line each, so none can leave the block.</param>
    /// <param name="diagnosis">Shown as it is, in a code block of its own.</param>
    public static Task<bool> Create(
        GitHubIssues issues, string title, string description, string reporter, (string Name, string? Value)[] metadata, string? diagnosis = null)
    {
        var lines = string.Join('\n', metadata.Select(m => $"{m.Name}: {OneLine(m.Value)}"));
        var body = $"""
            **Reported by:** `{OneLine(reporter)}`

            ## Description

            {description}

            ## Metadata

            ~~~text
            {lines}
            ~~~
            """;
        if (diagnosis is { Length: > 0 })
        {
            var fence = Fence(diagnosis);
            body += $"\n\n## Diagnosis\n\n{fence}text\n{diagnosis}\n{fence}";
        }

        // Without the token of the request: an athlete whose answer is lost has still reported.
        return issues.Create(title, body, Labels, CancellationToken.None);
    }

    /// <summary>Longer than any run of tildes of the text, which so cannot close the block.</summary>
    private static string Fence(string text)
    {
        var (longest, run) = (0, 0);
        foreach (var one in text)
        {
            run = one == '~' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return new string('~', Math.Max(3, longest + 1));
    }

    private static string OneLine(string? text)
    {
        var line = string.Join(' ', (text ?? "").Replace('`', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= MetadataMaxLength ? line : line[..MetadataMaxLength];
    }
}
