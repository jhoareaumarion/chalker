using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// ADR 0033: what each version changed, from the "Application" rows of the profile.
public class ChangelogTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static ChangelogEntry E(string version, string area, string text, string date = "2026-12-20") =>
        new(version, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), area, text);

    private static Minor M(string version, string? title, string date = "2026-12-20") =>
        new(version, DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), title);

    [Fact]
    public async Task The_profile_leads_to_the_changelog_with_the_history_by_day_folded_and_every_entry_once()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var profile = await (await browser.Get("/profile")).ReadHtml();
        Assert.NotNull(profile.QuerySelector("main a.row[href='/changelog']"));
        var page = await (await browser.Get("/changelog")).ReadHtml();

        // The file has no minor yet: the versions after v0.128 are "since" it, the older ones are the days.
        var history = Changelog.Entries.Where(e => e.Version.StartsWith("0.", StringComparison.Ordinal)
            && int.Parse(e.Version.Split('.')[1], System.Globalization.CultureInfo.InvariantCulture) <= 128).ToList();
        var days = page.QuerySelectorAll("#h-old ~ details");
        Assert.Equal(history.Select(e => e.Date).Distinct().Count(), days.Length);
        Assert.All(days, d => Assert.False(d.HasAttribute("open")));
        Assert.Equal(Changelog.Entries.Count, page.QuerySelectorAll("main li").Length);
    }

    [Fact]
    public async Task The_page_shows_the_versions_since_the_last_minor_then_the_minors_then_the_days()
    {
        _app.Changelog = Changelog.Group(
            [
                E("0.131.3", "Séances", "Bips pendant la séance"),
                E("0.131.1", "Application", "Liste des saisies"),
                E("0.130.4", "Skills, Accueil", "Renfo depuis l'accueil"),
                E("0.130.2", "Séances", "Tirage au dé"),
                E("0.129.1", "Profil", "Fuseau horaire"),
                E("0.50.0", "Séances", "Ancienne nouveauté", "2026-12-13"),
            ],
            [M("0.131.0", "Renfo pour un PR", "2026-12-16"), M("0.130.0", null, "2026-12-14")]);
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/changelog")).ReadHtml();

        Assert.Equal(["h-since", "h-deliveries", "h-old"], page.QuerySelectorAll("main h2").Select(h => h.Id));
        Assert.Equal("Depuis la version 0.131", page.QuerySelector("#h-since")!.TextContent);
        var since = page.QuerySelector("#h-since ~ div")!;
        Assert.Equal(["Séances", "Application"], since.QuerySelectorAll("h3").Select(h => h.TextContent));
        Assert.Contains("0.131.3", since.QuerySelector("li")!.TextContent);

        var deliveries = page.QuerySelectorAll("#h-deliveries ~ details");
        Assert.Equal([true, false], deliveries.Select(d => d.HasAttribute("open")));
        Assert.Equal("Renfo pour un PR", deliveries[0].QuerySelector("summary strong")!.TextContent);
        Assert.Contains("Version 0.131 · 16 décembre 2026 · 2 nouveautés", deliveries[0].QuerySelector("summary .small")!.TextContent);
        Assert.Equal("Version 0.130", deliveries[1].QuerySelector("summary strong")!.TextContent);
        Assert.Equal("14 décembre 2026 · 1 nouveauté", deliveries[1].QuerySelector("summary .small")!.TextContent);
        // Inside a minor: one card per page in navigation order, an entry of two pages under the first, no version.
        Assert.Equal(["Accueil", "Séances"], deliveries[0].QuerySelectorAll("h3").Select(h => h.TextContent));
        Assert.Contains("(aussi Skills)", deliveries[0].QuerySelector("li")!.TextContent);
        Assert.DoesNotContain("0.130.4", deliveries[0].TextContent);

        var days = page.QuerySelectorAll("#h-old ~ details");
        Assert.Single(days);
        Assert.False(days[0].HasAttribute("open"));
        Assert.Contains("· 0.50.0", days[0].QuerySelector("li")!.TextContent);
    }

    [Fact]
    public async Task The_section_since_the_last_minor_is_not_drawn_when_nothing_was_merged_after_it()
    {
        _app.Changelog = Changelog.Group([E("0.130.2", "Séances", "Tirage au dé")], [M("0.131.0", "Renfo")]);
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/changelog")).ReadHtml();

        Assert.Null(page.QuerySelector("#h-since"));
        Assert.NotNull(page.QuerySelector("#h-deliveries"));
    }

    [Fact]
    public void Grouping_puts_each_entry_once_under_the_first_page_of_the_navigation_order()
    {
        var view = Changelog.Group(
            [E("0.129.1", "Application", "a"), E("0.129.2", "Skills, Accueil", "b"), E("0.129.3", "Haltéro, Séances", "c")], []);

        Assert.Equal("0.128", view.Since!.After);
        Assert.Equal(["Accueil", "Séances", "Application"], view.Since.Pages.Select(p => p.Page));
        Assert.Equal("Skills", view.Since.Pages[0].Items[0].AlsoPage);
        Assert.Equal("Haltéro", view.Since.Pages[1].Items[0].AlsoPage);
        Assert.Empty(view.Deliveries);
        Assert.Empty(view.Days);
    }

    [Fact]
    public void Grouping_assigns_the_versions_after_the_previous_minor_up_to_each_minor()
    {
        var view = Changelog.Group(
            [E("0.132.1", "Haltéro", "since"), E("0.131.0", "Haltéro", "at"), E("0.130.5", "Haltéro", "b"), E("0.129.2", "Haltéro", "a")],
            [M("0.131.0", "Deux"), M("0.130.0", "Un")]);

        Assert.Equal("0.131", view.Since!.After);
        Assert.Equal(["0.131.0", "0.130.0"], view.Deliveries.Select(d => d.Minor.Version));
        Assert.Equal([2, 1], view.Deliveries.Select(d => d.Count));
    }

    [Fact]
    public void Every_entry_names_known_pages_and_a_short_text()
    {
        string[] pages = ["Accueil", "Séances", "Haltéro", "Skills", "Profil", "Application"];

        Assert.All(Changelog.Entries, e =>
        {
            Assert.All(e.Area.Split(", "), p => Assert.Contains(p, pages));
            Assert.InRange(e.Text.Length, 1, 80);
        });
    }
}
