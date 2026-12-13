using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #42: how far along I am, and what I unlocked last.
public class SkillProgressTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Without_achievements_the_counts_are_0_and_the_recent_list_is_empty()
    {
        var page = await List(await _app.SignedInBrowser(StubUser.Member()));

        Assert.Equal("0/34", page.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.Equal(["0/12", "0/5", "0/7", "0/3", "0/2", "0/5"], page.QuerySelectorAll(".skill-family .choice-group-count").Select(c => c.TextContent));
        Assert.Empty(page.QuerySelectorAll("[aria-labelledby=h-recent] .row"));
        Assert.StartsWith("Aucun skill acquis", page.QuerySelector("[aria-labelledby=h-recent] p")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Counts_and_the_5_latest_achievements_newest_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");
        foreach (var (key, date) in new[] { ("ring-row", "2026-01-01"), ("push-up", "2026-06-01"), ("wall-walk", "2026-02-01"), ("air-squat", "2026-05-01"), ("single-under", "2026-03-01"), ("rope-climb", "2026-04-01") })
        {
            await browser.Post($"/skills/{key}", token, ("Date", date));
        }

        var page = await List(browser);

        Assert.Equal("6/34", page.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.Equal(["1/12", "1/5", "1/7", "0/3", "1/2", "2/5"], page.QuerySelectorAll(".skill-family .choice-group-count").Select(c => c.TextContent));
        Assert.Equal(
            ["Push-up", "Air squat", "Rope climb", "Single-under", "Wall walk"],
            page.QuerySelectorAll("[aria-labelledby=h-recent] .row-title").Select(t => t.TextContent));
        Assert.Equal("1 juin 2026", page.QuerySelector("[aria-labelledby=h-recent] .row-end")!.TextContent);
    }

    private static async Task<IHtmlDocument> List(HttpClient browser)
    {
        var response = await browser.Get("/skills");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
