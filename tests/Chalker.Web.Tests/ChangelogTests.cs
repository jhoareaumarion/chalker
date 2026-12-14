using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// ADR 0033: what each version changed, from the "Application" rows of the profile.
public class ChangelogTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_profile_leads_to_the_changelog_listed_by_day_with_the_latest_open()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var profile = await (await browser.Get("/profile")).ReadHtml();
        Assert.NotNull(profile.QuerySelector("main a.row[href='/changelog']"));
        var page = await (await browser.Get("/changelog")).ReadHtml();

        var days = page.QuerySelectorAll("details");
        Assert.Equal(Changelog.Entries.Select(e => e.Date).Distinct().Count(), days.Length);
        Assert.Equal([true, false], days.Take(2).Select(d => d.HasAttribute("open")));
        Assert.Equal(Changelog.Entries.Count, page.QuerySelectorAll("details li").Length);
    }

    [Fact]
    public void Every_entry_names_known_pages_and_a_short_text()
    {
        string[] pages = ["Accueil", "Séances", "PRs", "Skills", "Profil", "Application"];

        Assert.All(Changelog.Entries, e =>
        {
            Assert.All(e.Area.Split(", "), p => Assert.Contains(p, pages));
            Assert.InRange(e.Text.Length, 1, 80);
        });
    }
}
