using System.Text.Json;

namespace Chalker.Web.Operations;

/// <summary>One thing a version brought, on one or two pages of Chalker (ADR 0033).</summary>
internal sealed record ChangelogEntry(string Version, DateOnly Date, string Area, string Text);

/// <summary>
/// What each version changed for athletes. The file holds the history; CI appends the versions after it from the
/// "Changelog:" lines of the pull requests before it builds the image.
/// </summary>
internal static class Changelog
{
    private sealed record File(string Through, IReadOnlyList<ChangelogEntry> Entries);

    /// <summary>Newest version first.</summary>
    public static IReadOnlyList<ChangelogEntry> Entries { get; } = Load();

    private static IReadOnlyList<ChangelogEntry> Load()
    {
        using var stream = typeof(Changelog).Assembly.GetManifestResourceStream("changelog.json")!;
        var file = JsonSerializer.Deserialize<File>(stream, JsonSerializerOptions.Web)!;
        return [.. file.Entries.OrderByDescending(e => System.Version.Parse(e.Version))];
    }
}
