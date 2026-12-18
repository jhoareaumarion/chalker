using System.Net;
using System.Text.Json;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #193, #194: the list of the pages copied to the phone.
public class OfflinePagesTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Every_listed_page_answers_and_the_list_names_the_athlete()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/offline/pages");
        using var list = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(Assert.Single(response.Headers.GetValues("Chalker-Athlete")), list.RootElement.GetProperty("athlete").GetString());
        var pages = list.RootElement.GetProperty("pages").EnumerateArray().Select(p => (Url: p.GetProperty("url").GetString()!, As: p.GetProperty("as").GetString()!)).ToList();
        Assert.Contains(("/sessions?shown=20", "/sessions"), pages);
        // #645: the two choice pages of « Planifier une séance », as « Nouvelle séance » is listed.
        Assert.Contains(("/sessions/plan/kind", "/sessions/plan/kind"), pages);
        Assert.Contains(("/sessions/plan/wod", "/sessions/plan/wod"), pages);
        Assert.Contains(pages, p => p.As.StartsWith("/skills/", StringComparison.Ordinal));
        foreach (var (url, _) in pages)
        {
            var page = await browser.Get(url);
            Assert.True(page.StatusCode == HttpStatusCode.OK, $"{url} answered {(int)page.StatusCode}");
        }
    }
}
