using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #972, ADR 0063: the section « Haltéro », its tabs, and « Prévoir ».
public class HalteroSectionTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData("/prs", "PR", "Haltéro · Chalker")]
    [InlineData("/prs/progress", "Progrès", "Haltéro : Progrès · Chalker")]
    [InlineData("/lifts", "Lifts", "Haltéro : Lifts · Chalker")]
    public async Task Each_page_of_the_section_has_its_title_and_its_tabs_with_itself_current(string path, string current, string title)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, path);

        Assert.Equal(title, page.Title);
        Assert.Equal("Haltéro", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Haltéro", page.QuerySelector(".mainnav a[aria-current=page]")!.TextContent);
        var tabs = page.QuerySelectorAll("main nav.anchor-bar a");
        Assert.Equal(["PR", "Progrès", "Lifts"], tabs.Select(a => a.TextContent));
        Assert.Equal(["/prs", "/prs/progress", "/lifts"], tabs.Select(a => a.GetAttribute("href")));
        Assert.Equal(current, Assert.Single(tabs, a => a.GetAttribute("aria-current") == "page").TextContent);
    }

    [Theory]
    [InlineData("/prs")]
    [InlineData("/lifts")]
    public async Task With_the_weight_hidden_the_section_has_no_tab_for_the_progress(string path)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // The setting is on the page « Poids » once there is a weigh-in.
        var weighed = await browser.Post("/profile/weight/new", await browser.AntiforgeryToken("/profile/weight/new"), ("Weight", "80"), ("Date", "2026-12-01"));
        Assert.Equal(HttpStatusCode.Redirect, weighed.StatusCode);
        await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "hide"));

        var page = await Page(browser, path);

        Assert.Equal(["PR", "Lifts"], page.QuerySelectorAll("main nav.anchor-bar a").Select(a => a.TextContent));
        Assert.Equal("/prs", (await browser.Get("/prs/progress")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_board_ends_with_two_buttons_and_the_sheet_offers_what_the_page_of_the_link_does()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // Without a record there is the button of the empty state only.
        var empty = await Page(browser, "/prs");
        Assert.Null(empty.QuerySelector("main .actionbar"));
        Assert.Null(empty.QuerySelector("dialog[data-sheet]"));
        Assert.Equal("/prs/new", empty.QuerySelector("main .empty a.btn-primary")!.GetAttribute("href"));

        await Record(browser, await LiftId("back squat"));
        var board = await Page(browser, "/prs");
        var bar = board.QuerySelectorAll("main .actionbar a");
        Assert.Equal(["/prs/plan", "/prs/new"], bar.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Prévoir", "Enregistrer un max"], bar.Select(a => a.TextContent.Trim()));
        Assert.True(bar[0].HasAttribute("data-sheet-open"));
        Assert.DoesNotContain("btn-primary", bar[0].ClassList);
        Assert.Contains("btn-primary", bar[1].ClassList);

        var choice = await Page(browser, "/prs/plan");
        Assert.Equal("Prévoir", choice.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Haltéro", choice.QuerySelector(".mainnav a[aria-current=page]")!.TextContent);
        Assert.Equal("/prs", choice.QuerySelector(".back-title a")!.GetAttribute("href"));
        foreach (var rows in new[] { choice.QuerySelectorAll("main a.row"), board.QuerySelectorAll("dialog[data-sheet] a.row") })
        {
            Assert.Equal(["/prs/session", "/prs/renfo"], rows.Select(a => a.GetAttribute("href")));
            Assert.Equal(["Séance PR", "Renfo"], rows.Select(a => a.QuerySelector(".row-title")!.TextContent));
        }

        var copies = await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("\"/prs/plan\"", copies, StringComparison.Ordinal);
    }

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task Record(HttpClient browser, Guid lift)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", 1.ToString(CultureInfo.InvariantCulture)), ("Load", "100"), ("Date", "2026-12-01"), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
