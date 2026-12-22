using System.Text.Json;

namespace Chalker.Web.Operations;

/// <summary>One thing a version brought, on one or two pages of Chalker (ADR 0033).</summary>
internal sealed record ChangelogEntry(string Version, DateOnly Date, string Area, string Text);

/// <summary>A minor version: a completed milestone (or several), with the French title of its "Changelog:" line (ADR 0050).</summary>
internal sealed record Minor(string Version, DateOnly Date, string? Title);

/// <summary>One entry of a page's list: the other page it names, and the version it came with.</summary>
internal sealed record ChangelogItem(string Text, string Version, string? AlsoPage);

/// <summary>The entries of one page, in a block.</summary>
internal sealed record ChangelogPage(string Page, IReadOnlyList<ChangelogItem> Items);

/// <summary>The versions since the latest minor; <c>After</c> is that minor as "X.Y".</summary>
internal sealed record ChangelogSince(string After, IReadOnlyList<ChangelogPage> Pages);

/// <summary>A minor version with the entries of every version after the previous minor.</summary>
internal sealed record ChangelogDelivery(Minor Minor, int Count, IReadOnlyList<ChangelogPage> Pages)
{
    /// <summary>"X.Y" of the minor.</summary>
    public string Name => Changelog.MajorMinor(Minor.Version);
}

/// <summary>The versions up to the first minor, grouped by day.</summary>
internal sealed record ChangelogDay(DateOnly Date, int Versions, IReadOnlyList<ChangelogPage> Pages);

internal sealed record ChangelogView(
    ChangelogSince? Since, IReadOnlyList<ChangelogDelivery> Deliveries, IReadOnlyList<ChangelogDay> Days);

/// <summary>
/// What each version changed for athletes. The file holds the history; CI appends the versions after it from the
/// "Changelog:" lines of the pull requests, and the minor versions from the annotated tags, before it builds the
/// image.
/// </summary>
internal static class Changelog
{
    /// <summary>The pages in the order of the navigation, "Application" last.</summary>
    private static readonly string[] Pages = ["Accueil", "Séances", "Haltéro", "Skills", "Profil", "Application"];

    /// <summary>The last version of the history, before the first minor of ADR 0050: these are grouped by day.</summary>
    private const string HistoryThrough = "0.128";

    private sealed record File(string Through, IReadOnlyList<ChangelogEntry> Entries, IReadOnlyList<Minor>? Minors);

    /// <summary>Newest version first.</summary>
    public static IReadOnlyList<ChangelogEntry> Entries { get; }

    /// <summary>Newest version first.</summary>
    public static IReadOnlyList<Minor> Minors { get; }

    static Changelog()
    {
        using var stream = typeof(Changelog).Assembly.GetManifestResourceStream("changelog.json")!;
        var file = JsonSerializer.Deserialize<File>(stream, JsonSerializerOptions.Web)!;
        Entries = [.. file.Entries.OrderByDescending(e => Version.Parse(e.Version))];
        Minors = [.. (file.Minors ?? []).OrderByDescending(m => Version.Parse(m.Version))];
        Current = Group(Entries, Minors);
    }

    /// <summary>What the page shows.</summary>
    public static ChangelogView Current { get; }

    public static string MajorMinor(string version)
    {
        var parsed = Version.Parse(version);
        return $"{parsed.Major}.{parsed.Minor}";
    }

    /// <summary>ADR 0050 section 5: since the latest minor, each minor, then the history by day.</summary>
    public static ChangelogView Group(IEnumerable<ChangelogEntry> entries, IEnumerable<Minor> minors)
    {
        var ascending = minors.OrderBy(m => Version.Parse(m.Version)).ToList();
        var history = Version.Parse(HistoryThrough + ".0");
        var recent = new List<ChangelogEntry>();
        var past = new List<ChangelogEntry>();
        foreach (var entry in entries)
        {
            var version = Version.Parse(entry.Version);
            (version.Major == 0 && version.Minor <= history.Minor ? past : recent).Add(entry);
        }

        // An entry belongs to the first minor at or after its version; with none, it is since the latest minor.
        var byMinor = recent.ToLookup(e => ascending.FirstOrDefault(m => Version.Parse(m.Version) >= Version.Parse(e.Version)));
        var since = byMinor[null!].ToList();
        var deliveries = ascending
            .Where(m => byMinor[m].Any())
            .Select(m => new ChangelogDelivery(m, byMinor[m].Count(), ByPage(byMinor[m])))
            .Reverse()
            .ToList();
        var days = past.GroupBy(e => e.Date).OrderByDescending(d => d.Key)
            .Select(d => new ChangelogDay(d.Key, d.Select(e => e.Version).Distinct().Count(), ByPage(d)))
            .ToList();
        return new ChangelogView(
            since.Count == 0 ? null : new ChangelogSince(ascending.Count == 0 ? HistoryThrough : MajorMinor(ascending[^1].Version), ByPage(since)),
            deliveries,
            days);
    }

    /// <summary>One block per page in the order of the navigation; an entry of two pages is under the first, newest first.</summary>
    private static List<ChangelogPage> ByPage(IEnumerable<ChangelogEntry> entries)
    {
        var items = entries
            .OrderByDescending(e => Version.Parse(e.Version))
            .Select(e =>
            {
                var areas = e.Area.Split(", ").OrderBy(a => Array.IndexOf(Pages, a)).ToList();
                return (Page: areas[0], Item: new ChangelogItem(e.Text, e.Version, areas.Count > 1 ? areas[1] : null));
            })
            .ToList();
        return [.. items.GroupBy(i => i.Page).OrderBy(g => Array.IndexOf(Pages, g.Key))
            .Select(g => new ChangelogPage(g.Key, [.. g.Select(i => i.Item)]))];
    }
}
