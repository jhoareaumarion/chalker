using Chalker.Web.Operations;
using Site = Chalker.Web.Operations.Changelog;

namespace Chalker.Comparison.Subjects;

/// <summary>What the page Nouveautés shows of the history (ADR 0050): <see cref="Site.Group"/>.</summary>
internal sealed class Changelog : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing at all", [], []);
        yield return Of("Without a minor, everything after v0.128 is since it",
            [E("1.0.0", "Profil", "a"), E("0.129.0", "Skills", "b")], []);
        yield return Of("v0.128 and its patches are history, grouped by day, the newest day first",
            [E("0.129.0", "Skills", "since"), E("0.128.9", "Accueil", "b", "2026-12-14"), E("0.128.0", "Séances", "c", "2026-12-13")], []);
        yield return Of("Two entries of a day and of a version count the version once",
            [E("0.2.0", "Profil", "a"), E("0.2.0", "Accueil", "b"), E("0.1.0", "Accueil", "c")], []);
        yield return Of("A version at its minor belongs to it, the next patch to what is since",
            [E("0.131.1", "Haltéro", "after"), E("0.131.0", "Haltéro", "at"), E("0.130.5", "Haltéro", "b"), E("0.129.2", "Haltéro", "a")],
            [M("0.131.0", "Deux"), M("0.130.0", null)]);
        yield return Of("Versions are compared as numbers",
            [E("0.200.10", "Accueil", "ten"), E("0.200.2", "Accueil", "two"), E("1.0.0", "Accueil", "major")],
            [M("0.200.2", "Deux"), M("0.200.10", "Dix")]);
        yield return Of("A minor without an entry is not shown, and names what is since it",
            [E("0.132.1", "Skills", "a")], [M("0.132.0", "Vide")]);
        yield return Of("An entry of two pages is under the first of the navigation, and the pages keep its order",
            [E("0.129.1", "Application", "a"), E("0.129.2", "Skills, Accueil", "b"), E("0.129.3", "Haltéro, Séances", "c"), E("0.129.4", "Profil", "d")], []);
        yield return Of("Entries of one version keep the order of the file",
            [E("0.129.1", "Séances", "first"), E("0.129.1", "Séances", "second")], []);
    }

    private static ChangelogEntry E(string version, string area, string text, string date = "2026-12-20") =>
        new(version, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), area, text);

    private static Minor M(string version, string? title) => new(version, new DateOnly(2026, 12, 20), title);

    // Given newest first, as the site reads its file.
    private static Case Of(string name, ChangelogEntry[] entries, Minor[] minors) =>
        new(name, new { entries, minors }, () => Site.Group(entries, minors));
}
