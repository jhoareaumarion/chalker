using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #944: what Chalker does with the data is readable without signing in.
public class PrivacyPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task An_anonymous_visitor_reads_the_page_without_navigation_or_cookie()
    {
        var response = await _app.CreateBrowser().Get("/privacy");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var page = await response.ReadHtml();
        Assert.Equal("Confidentialité", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("2026-12-22", page.QuerySelector("main time")!.GetAttribute("datetime"));
        Assert.Equal("22 décembre 2026", page.QuerySelector("main time")!.TextContent);
        Assert.Contains("toutes tes pesées passées", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("nav, .back-title, form"));
        var mails = page.QuerySelectorAll("main a[href^='mailto:']");
        Assert.Equal(3, mails.Length);
        Assert.All(mails, a => Assert.Equal("mailto:" + a.TextContent, a.GetAttribute("href")));
        Assert.Equal("https://www.cnil.fr/", page.QuerySelector("main a[href^='http']")!.GetAttribute("href"));
        // Nothing is loaded from another site.
        Assert.All(page.QuerySelectorAll("script[src], link[href], img[src], use[href]"),
            e => Assert.StartsWith("/", e.GetAttribute("src") ?? e.GetAttribute("href"), StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_athlete_keeps_the_navigation_and_gets_the_way_back_to_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/privacy")).ReadHtml();

        Assert.NotNull(page.QuerySelector("nav.mainnav a[href='/profile'][aria-current='page']"));
        Assert.NotNull(page.QuerySelector(".back-title a[href='/profile']"));
    }

    [Fact]
    public async Task Someone_signed_in_without_access_reads_it_without_navigation()
    {
        var browser = _app.CreateBrowser();
        await _app.SignIn(browser, new StubUser("stranger", "Stranger", "stranger"));

        var response = await browser.Get("/privacy");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Confidentialité", page.QuerySelector("h1")!.TextContent);
        Assert.Null(page.QuerySelector("nav"));
    }

    [Theory]
    [InlineData("/error/access-denied")]
    [InlineData("/error/signin-unavailable")]
    [InlineData("/profile/reset/done")]
    public async Task The_signed_out_pages_link_to_it(string path)
    {
        var page = await (await _app.CreateBrowser().Get(path)).ReadHtml();

        Assert.Equal("Confidentialité", page.QuerySelector("main a[href='/privacy']")!.TextContent);
    }

    [Fact]
    public async Task The_profile_links_to_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();

        Assert.Equal("Confidentialité", page.QuerySelector("main a[href='/privacy']")!.TextContent.Trim());
    }
}
