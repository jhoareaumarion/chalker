using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #610, #693: the one session of Aujourd'hui (a plan of today, else a session done today) as the card of the sessions list.
public class HomeTodayTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    // Noon in Paris, a fixed date after the real clock (it cannot go back), so that a day never changes during a test.
    public async ValueTask InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Time.SetUtcNow(new DateTimeOffset(2037, 6, 15, 10, 0, 0, TimeSpan.Zero));
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static async Task<string> Plan(HttpClient browser, string skill, DateOnly date, string time)
    {
        var saved = await browser.Post($"/sessions/plan?skill={skill}", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + time), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        return Html.SessionId(saved.Headers.Location!.OriginalString);
    }

    private async Task<string> Log(HttpClient browser, DateOnly date, string description = "Run")
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", description));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Html.SessionId(response.Headers.Location!.OriginalString);
    }

    private static async Task Rate(HttpClient browser, string id)
    {
        var response = await browser.Post($"/sessions/{id}/rpe", await browser.AntiforgeryToken($"/sessions/{id}/rpe"), ("Rpe", "6"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static string[] Ids(IElement block) => [.. block.QuerySelectorAll("li.card.session-fold").Select(c => c.Id!)];

    private static IElement? Waiting(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-wait]");

    private static IElement Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-today]")!;

    [Fact]
    public async Task Of_two_plans_today_the_earliest_shows_with_Lancer_even_when_its_time_has_passed_and_the_next_takes_its_place_once_done()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "knee-push-up", Today, "21:00");
        var early = await Plan(browser, "ring-row", Today, "07:00");

        var page = await (await browser.Get("/")).ReadHtml();
        var block = Block(page);

        var card = Assert.Single(block.QuerySelectorAll("li.card.session-fold.planned"));
        Assert.Equal($"session-{early}", card.Id);
        Assert.Equal("h3", card.QuerySelector(".session-head > .item-title")!.TagName.ToLowerInvariant());
        Assert.Equal($"/sessions/{early}/run", card.QuerySelector("a.run-chip")!.GetAttribute("href"));
        Assert.Equal($"/sessions/{early}", card.QuerySelector("a.stretched")!.GetAttribute("href"));
        Assert.Null(block.QuerySelector("p.muted"));
        Assert.Null(block.QuerySelector(".day-sep"));
        var start = block.QuerySelector(".btn-row a[data-new-session]")!;
        Assert.Equal("Faire une séance", start.TextContent.Trim());
        Assert.Equal("btn", start.ClassName);
        Assert.Equal(["/sessions/choose", "/sessions/plan/kind"], block.QuerySelectorAll(".btn-row a").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Faire une séance", "Planifier une séance"], block.QuerySelectorAll(".btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal("btn", block.QuerySelector(".btn-row a[href='/sessions/plan/kind']")!.ClassName);
    }

    [Fact]
    public async Task Once_the_earliest_plan_is_gone_the_next_plan_of_today_takes_its_place()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var late = await Plan(browser, "knee-push-up", Today, "21:00");
        var early = await Plan(browser, "ring-row", Today, "07:00");
        await DeletePlan(early);

        Assert.Equal([$"session-{late}"], Ids(Block(await (await browser.Get("/")).ReadHtml())));
    }

    private async Task DeletePlan(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlAsync($"DELETE FROM sessions WHERE id = {Guid.Parse(id)}", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_plan_of_today_wins_over_a_done_session_which_waits_in_En_attente()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var plan = await Plan(browser, "ring-row", Today, "18:00");
        var done = await Log(browser, Today);

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal([$"session-{plan}"], Ids(Block(page)));
        Assert.Equal([$"session-{done}"], Ids(Waiting(page)!));
    }

    [Fact]
    public async Task One_done_session_today_shows_with_the_RPE_chip_then_with_its_RPE_and_Aujourdhui_keeps_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, Today);

        var page = await (await browser.Get("/")).ReadHtml();

        var card = Assert.Single(Block(page).QuerySelectorAll("li.card.session-fold"));
        Assert.Equal($"session-{id}", card.Id);
        Assert.Equal($"/sessions/{id}/rpe", card.QuerySelector("a.rpe-ask-chip")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector(".btn-rpe"));
        Assert.Null(Block(page).QuerySelector("p.muted"));
        Assert.Equal("btn", Block(page).QuerySelector(".btn-row a[data-new-session]")!.ClassName);
        Assert.True(Waiting(page)!.HasAttribute("hidden"));
        Assert.Empty(Waiting(page)!.QuerySelectorAll("li.card.session-fold"));

        await Rate(browser, id);
        page = await (await browser.Get("/")).ReadHtml();

        card = Assert.Single(Block(page).QuerySelectorAll("li.card.session-fold"));
        Assert.Equal($"session-{id}", card.Id);
        Assert.Null(card.QuerySelector(".rpe-ask-chip"));
        Assert.Contains("RPE 6", card.QuerySelector(".rpe-chip")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("btn", Block(page).QuerySelector(".btn-row a[data-new-session]")!.ClassName);
    }

    [Fact]
    public async Task The_latest_rated_session_gives_way_to_an_earlier_one_without_RPE()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var earlier = await Log(browser, Today);
        var latest = await Log(browser, Today);
        await Rate(browser, latest);

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal([$"session-{earlier}"], Ids(Block(page)));
        Assert.NotNull(Block(page).QuerySelector("a.rpe-ask-chip"));
        Assert.Empty(Waiting(page)!.QuerySelectorAll("li.card.session-fold"));
    }

    [Fact]
    public async Task Of_two_sessions_without_RPE_the_latest_shows_and_the_other_waits_with_the_same_chip()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var earlier = await Log(browser, Today);
        var latest = await Log(browser, Today);

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal([$"session-{latest}"], Ids(Block(page)));
        Assert.NotNull(Block(page).QuerySelector("a.rpe-ask-chip"));
        var waiting = Waiting(page)!;
        Assert.Equal([$"session-{earlier}"], Ids(waiting));
        Assert.NotNull(waiting.QuerySelector("a.rpe-ask-chip"));
        Assert.Null(page.QuerySelector(".btn-rpe"));
    }

    [Fact]
    public async Task Of_two_rated_sessions_the_latest_shows_and_En_attente_is_hidden()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var earlier = await Log(browser, Today);
        var latest = await Log(browser, Today);
        await Rate(browser, earlier);
        await Rate(browser, latest);

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal([$"session-{latest}"], Ids(Block(page)));
        Assert.True(Waiting(page)!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task A_yesterdays_unrated_session_waits_and_a_later_plan_alone_leaves_the_block_with_one_sentence_and_the_primary_button()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var yesterday = await Log(browser, Today.AddDays(-1));
        await Plan(browser, "ring-row", Today.AddDays(2), "10:00");

        var page = await (await browser.Get("/")).ReadHtml();
        var block = Block(page);

        Assert.Equal("Rien de prévu aujourd’hui.", block.QuerySelector("p.muted")!.TextContent);
        Assert.Empty(block.QuerySelectorAll("li.card.session-fold"));
        Assert.Equal("btn btn-primary", block.QuerySelector(".btn-row a[data-new-session]")!.ClassName);
        Assert.Equal(["Faire une séance", "Planifier une séance"], block.QuerySelectorAll(".btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal("btn", block.QuerySelector(".btn-row a[href='/sessions/plan/kind']")!.ClassName);
        Assert.Equal([$"session-{yesterday}"], Ids(Waiting(page)!));
    }

    [Fact]
    public async Task A_plan_of_a_past_day_is_not_shown_in_Aujourdhui()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "ring-row", Today, "10:00");
        _app.Time.Advance(TimeSpan.FromDays(1));
        browser = await _app.SignedInBrowser(StubUser.Member());

        var block = Block(await (await browser.Get("/")).ReadHtml());

        Assert.Equal("Rien de prévu aujourd’hui.", block.QuerySelector("p.muted")!.TextContent);
        Assert.Empty(block.QuerySelectorAll("li.card.session-fold"));
    }

    [Fact]
    public async Task No_session_is_shown_twice_on_the_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today.AddDays(-1));
        await Log(browser, Today);
        await Log(browser, Today);
        await Plan(browser, "ring-row", Today, "09:00");

        var ids = (await (await browser.Get("/")).ReadHtml()).QuerySelectorAll("main li.card.session-fold").Select(c => c.Id).ToList();

        Assert.Equal(4, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }
}
