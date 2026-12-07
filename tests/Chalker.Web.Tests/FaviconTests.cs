using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #118: the brand mark is the favicon of every page, signed in or not.
public class FaviconTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Every_page_links_the_brand_mark_as_its_favicon_and_it_is_served()
    {
        var signedIn = await _app.SignedInBrowser(StubUser.Member());
        var pages = new[] { (signedIn, "/"), (signedIn, "/sessions"), (_app.CreateBrowser(), "/error/404"), (_app.CreateBrowser(), "/error/access-denied") };

        foreach (var (browser, path) in pages)
        {
            var page = await (await browser.Get(path)).ReadHtml();
            var icon = Assert.Single(page.QuerySelectorAll("link[rel=icon]"));
            Assert.Equal("image/svg+xml", icon.GetAttribute("type"));
            var href = icon.GetAttribute("href")!;
            Assert.StartsWith("/assets/favicon.svg?v=", href, StringComparison.Ordinal);

            var file = await _app.CreateBrowser().Get(href);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("image/svg+xml", file.Content.Headers.ContentType?.MediaType);
        }
    }
}
