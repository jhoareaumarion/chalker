using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #645, ADR 0049: « Planifier une séance » asks the kind of session, then the WOD choice: pages of plain links that store nothing.
public class PlanKindTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_kinds_are_four_plain_links_in_order_and_the_back_arrow_leads_home()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/sessions/plan/kind");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Planifier une séance", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        Assert.Equal("Quel type de séance ?", page.QuerySelector("main h1")!.TextContent.Trim());
        var rows = page.QuerySelectorAll("main ul.list a.row");
        Assert.Equal(["WOD", "Renfo haltéro", "PR", "Renfo Skill"], rows.Select(r => r.QuerySelector(".row-title")!.TextContent));
        Assert.Equal(["/sessions/plan/wod", "/prs/renfo", "/prs/session", "/skills/renfo"], rows.Select(r => r.GetAttribute("href")));
        Assert.Empty(page.QuerySelectorAll("main form, main button, main input"));
        Assert.Equal("/", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_wod_choice_is_the_benchmark_catalogue_or_the_free_form_in_plan_mode()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/sessions/plan/wod");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Planifier · WOD", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        Assert.Equal("Quel WOD ?", page.QuerySelector("main h1")!.TextContent.Trim());
        var rows = page.QuerySelectorAll("main ul.list a.row");
        Assert.Equal(["Benchmark", "Libre"], rows.Select(r => r.QuerySelector(".row-title")!.TextContent));
        Assert.Equal(["/sessions/benchmarks?plan=1", "/sessions/new?plan=1"], rows.Select(r => r.GetAttribute("href")));
        Assert.Empty(page.QuerySelectorAll("main form, main button, main input"));
        Assert.Equal("/sessions/plan/kind", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Both_choice_pages_ask_for_sign_in_without_a_session()
    {
        foreach (var path in new[] { "/sessions/plan/kind", "/sessions/plan/wod" })
        {
            var response = await _app.CreateBrowser().Get(path);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), response.Headers.Location!.ToString(), StringComparison.Ordinal);
        }
    }
}
