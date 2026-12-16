using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #38: record several parts in one session.
public class SeveralPartsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static List<PartForm> Parts(params string[] descriptions) => [.. descriptions.Select(d => new PartForm { Description = d })];

    [Fact]
    public async Task The_tools_are_unavailable_where_they_cannot_act()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var single = await (await browser.Get("/sessions/new")).ReadHtml();
        Assert.Equal(3, single.QuerySelectorAll("#partie-1 > .part-bar button[disabled]").Length);
        Assert.Equal("Ajouter une partie", single.QuerySelector(".add-part button[data-act=add-part]")!.TextContent.Trim());

        var two = await Post(browser, [("Parts[0].Description", "a"), ("Parts[1].Type", ""), ("Action", "mv-open-1")]);
        Assert.Equal(["up"], two.QuerySelectorAll("#partie-1 > .part-bar button[disabled]").Select(b => b.GetAttribute("data-act")));
        Assert.Equal(["down"], two.QuerySelectorAll("#partie-2 > .part-bar button[disabled]").Select(b => b.GetAttribute("data-act")));
        Assert.Equal("Retirer la partie 2", two.QuerySelector("#partie-2 button[data-act=remove]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task At_ten_parts_add_part_is_unavailable()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = Enumerable.Range(0, 10).SelectMany(i => new[] { ($"Parts[{i}].Type", "free_form"), ($"Parts[{i}].Description", $"P{i + 1}") }).ToList();

        var page = await Post(browser, [.. fields, ("Action", "mv-open-1")]);

        Assert.Equal(10, page.QuerySelectorAll("section.part").Length);
        Assert.NotNull(page.QuerySelector(".add-part button[data-act=add-part][disabled]"));
        Assert.Equal("Une séance a 10 parties au plus.", page.QuerySelector(".add-part .hint")!.TextContent);
    }

    [Fact]
    public async Task Saved_parts_are_shown_in_the_arranged_order_open_and_closed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Save(browser, [
            ("Parts[0].Type", "emom"), ("Parts[0].Description", "Skill"), ("Parts[0].IntervalSeconds", "60"), ("Parts[0].IntervalCount", "10"), ("Parts[0].TotalReps", "100"),
            ("Parts[1].Type", "for_time"), ("Parts[1].Description", "Fran"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "6"), ("Parts[1].TimeSec", "48"),
            ("Parts[2].Type", "free_form"), ("Parts[2].Description", "Cool-down")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal(["EMOM 10′", "For Time", "Libre"], detail.QuerySelectorAll("main .session-fold-body > section:not(.lift-anatomy) h3.session-fold-part").Select(t => t.TextContent));
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(["EMOM 10′", "For Time", "Libre"], list.QuerySelector("main summary h2")!.FirstChild!.TextContent.Split(" + "));
    }

    [Fact]
    public async Task One_invalid_part_saves_nothing_and_is_marked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Save(browser, [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Fine"), ("Parts[1].Type", "amrap"), ("Parts[1].Description", "Cindy"), ("Parts[1].DurationMin", ""), ("Parts[1].Rounds", "5")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Null(page.QuerySelector("#partie-1 .tag-error"));
        Assert.Equal("À corriger", page.QuerySelector("#partie-2 .tag-error")!.TextContent);
        Assert.Equal(["#p2-dur-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Partie 2 : Indique la durée.", page.QuerySelector(".error-summary a")!.TextContent);
        Assert.Equal("Fine", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold"));
    }

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) =>
        await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields]);
    }
}
