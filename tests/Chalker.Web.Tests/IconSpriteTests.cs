using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// The icon sprite is cached as immutable: every reference carries its file version, so an icon added to the
// sprite (such as i-minus of the "Nombre de fois" stepper) shows in a browser that cached the older sprite.
public class IconSpriteTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Every_icon_references_the_versioned_sprite_and_it_is_served()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].Times", "2"), ("Action", "more-1"))).ReadHtml();

        var hrefs = page.QuerySelectorAll("svg.icon use").Select(use => use.GetAttribute("href")!).ToList();
        Assert.NotEmpty(hrefs);
        Assert.All(hrefs, href => Assert.Matches(@"^/assets/icons\.svg\?v=[^#]+#i-[a-z]+$", href));
        Assert.Contains(hrefs, href => href.EndsWith("#i-minus", StringComparison.Ordinal));

        var file = await _app.CreateBrowser().Get(hrefs[0].Split('#')[0]);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Contains("id=\"i-minus\"", await file.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }
}
