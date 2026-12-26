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
        // Copied one after the other, slowly: what enters a session comes first, before the many pages that only show something.
        Assert.Equal(
            ["/", "/outbox", "/sessions/new", "/sessions/new/steps", "/sessions/new/filled", "/sessions/choose", "/sessions/choose/wod", "/sessions", "/prs", "/prs/new", "/prs/plan", "/lifts"],
            pages.Take(12).Select(p => p.As));
        Assert.Contains(("/sessions?shown=20", "/sessions"), pages);
        // #704: the two choice pages of « Nouvelle séance », not their old addresses.
        Assert.Contains(("/sessions/choose", "/sessions/choose"), pages);
        Assert.Contains(("/sessions/choose/wod", "/sessions/choose/wod"), pages);
        Assert.Contains(("/sessions/new/steps", "/sessions/new/steps"), pages);
        Assert.Contains(("/sessions/new/filled", "/sessions/new/filled"), pages);
        Assert.DoesNotContain(pages, p => p.As is "/sessions/plan/kind" or "/sessions/plan/wod");
        Assert.Contains(pages, p => p.As.StartsWith("/skills/", StringComparison.Ordinal));
        foreach (var (url, _) in pages)
        {
            var page = await browser.Get(url);
            Assert.True(page.StatusCode == HttpStatusCode.OK, $"{url} answered {(int)page.StatusCode}");
        }
    }
}
