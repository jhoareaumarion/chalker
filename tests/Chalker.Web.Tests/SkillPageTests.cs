using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #29: a skill, its state and its prerequisites.
public class SkillPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_skill_page_shows_its_prerequisites_and_what_it_leads_to_with_their_states()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/ring-muscle-up");

        Assert.Equal("Ring muscle-up", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("Poussée et anneaux", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("/skills/tree/pushing", page.QuerySelector("a.text-link")!.GetAttribute("href"));
        Assert.Equal(["Ring dip", "Chest-to-bar pull-up"], Titles(page, "h-pre"));
        Assert.Equal(["Strict ring muscle-up"], Titles(page, "h-next"));
        Assert.All(page.QuerySelectorAll(".row .state"), s => Assert.Equal("Verrouillé", s.TextContent));
    }

    [Fact]
    public async Task A_first_and_a_last_skill_say_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.StartsWith("Aucun prérequis", (await Get(browser, "/skills/ring-row")).QuerySelector("[aria-labelledby=h-pre] p")!.TextContent, StringComparison.Ordinal);
        Assert.StartsWith("Fin de branche", (await Get(browser, "/skills/toes-to-bar")).QuerySelector("[aria-labelledby=h-next] p")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_skill_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/skills/no-such-skill")).StatusCode);
    }

    private static List<string> Titles(IHtmlDocument page, string heading) =>
        [.. page.QuerySelectorAll($"[aria-labelledby={heading}] .row-title").Select(e => e.TextContent)];

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
