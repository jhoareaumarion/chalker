using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #511, ADR 0044: the welcome page before step 1 of the first arrival.
public class StartWelcomeTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_welcome_page_has_one_central_button_to_step_1_and_no_step_number()
    {
        var response = await (await _app.SignedInBrowser(StubUser.Member())).Get("/start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Bienvenue sur Chalker", page.QuerySelector("main h1")!.TextContent);
        var buttons = page.QuerySelectorAll("main a.btn").ToList();
        var button = Assert.Single(buttons);
        Assert.Equal("Commencer", button.TextContent.Trim());
        Assert.Equal("/start/skills", button.GetAttribute("href"));
        Assert.Null(page.QuerySelector("main .eyebrow"));
    }

    [Fact]
    public async Task The_welcome_page_needs_a_signed_in_athlete()
    {
        var response = await _app.CreateBrowser().Get("/start");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
