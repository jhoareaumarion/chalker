using System.Net;
using Chalker.Web.Tests.Infrastructure;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Web.Tests;

// #30: see my past sessions.
public class SessionListTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task Without_sessions_an_empty_state_offers_a_new_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal("Aucune séance pour l'instant", page.QuerySelector("main .empty h2")!.TextContent);
        Assert.Equal("/sessions/new", page.QuerySelector("main .empty a.btn-primary")!.GetAttribute("href"));
        Assert.Empty(page.QuerySelectorAll("main .card-link"));
    }

    [Fact]
    public async Task Sessions_are_listed_newest_date_first_then_newest_created_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var old = await Log(browser, Today.AddDays(-2));
        var morning = await Log(browser, Today);
        var yesterday = await Log(browser, Today.AddDays(-1));
        var evening = await Log(browser, Today);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal([evening, morning, yesterday, old], Links(page));
    }

    [Fact]
    public async Task A_row_is_headed_by_the_date_shows_each_part_type_and_leads_to_the_detail()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var date = new DateOnly(2026, 12, 3);
        var detail = await Log(browser, date);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        // #79: a session has no title; the date heads its row.
        var row = Assert.Single(page.QuerySelectorAll("main .card-link"));
        Assert.Equal("Jeu. 3 déc. 2026", row.QuerySelector("h2.item-title a")!.TextContent);
        Assert.Null(row.QuerySelector(".eyebrow, .untitled"));
        Assert.Equal(["Libre"], row.QuerySelectorAll(".parts-summary .tag-type").Select(t => t.TextContent));
        Assert.Empty(row.QuerySelectorAll(".parts-summary-score"));
        var link = row.QuerySelector("a.stretched")!.GetAttribute("href")!;
        Assert.Equal(detail, link);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(link)).StatusCode);
    }

    [Fact]
    public async Task More_than_20_sessions_are_shown_20_at_a_time_with_a_way_to_the_next_20()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        for (var i = 1; i <= 21; i++)
        {
            await Log(browser, Today.AddDays(-i));
        }

        var first = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(20, first.QuerySelectorAll("main .card-link").Length);
        var more = first.QuerySelector("main a.btn-block[href^='/sessions?shown=']")!;
        Assert.Equal("Afficher les 20 suivantes", more.TextContent);
        Assert.Equal("/sessions?shown=40#s-21", more.GetAttribute("href"));

        var next = await (await browser.Get("/sessions?shown=40")).ReadHtml();

        Assert.Equal(21, next.QuerySelectorAll("main .card-link").Length);
        Assert.Equal(SessionDate.Heading(Today.AddDays(-21), "ddd d MMM yyyy"), next.QuerySelector("main #s-21 .item-title")!.TextContent);
        Assert.Null(next.QuerySelector("main a.btn-block[href^='/sessions?shown=']"));
    }

    [Fact]
    public async Task The_list_holds_only_my_own_sessions()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("list-athlete-b", "Athlete B"));
        await Log(other, Today);
        var me = await _app.SignedInBrowser(StubUser.Member("list-athlete-a", "Athlete A"));
        var mine = await Log(me, Today);

        var page = await (await me.Get("/sessions")).ReadHtml();

        Assert.Equal([mine], Links(page));
    }

    /// <summary>Logs a session and returns its detail path. Time moves on a second, so creation times differ.</summary>
    private static IEnumerable<string?> Links(AngleSharp.Html.Dom.IHtmlDocument page) =>
        page.QuerySelectorAll("main .card-link a.stretched").Select(a => a.GetAttribute("href"));

    private async Task<string> Log(HttpClient browser, DateOnly date)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await browser.AntiforgeryToken("/sessions/new");
        var response = await browser.Post("/sessions/new", token, ("Date", date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), ("Notes", ""), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }
}
