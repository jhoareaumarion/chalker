using System.Globalization;
using AngleSharp.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #610: the plans of today, or the next one, as the cards of the sessions list, on the home page.
public class HomeTodayTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static async Task<string> Plan(HttpClient browser, string skill, DateOnly date, string time)
    {
        var saved = await browser.Post($"/sessions/plan?skill={skill}", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T" + time), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        return Html.SessionId(saved.Headers.Location!.OriginalString);
    }

    private static IElement Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-today]")!;

    [Fact]
    public async Task Plans_of_today_are_shown_as_list_cards_in_time_order_with_Lancer_and_Faire_une_seance_plain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var late = await Plan(browser, "knee-push-up", Today, "21:00");
        var early = await Plan(browser, "ring-row", Today, "07:00");

        var response = await browser.Get("/");
        Assert.True(response.IsSuccessStatusCode);
        var block = Block(await response.ReadHtml());

        var cards = block.QuerySelectorAll("li.card.session-fold.planned");
        Assert.Equal([$"session-{early}", $"session-{late}"], cards.Select(c => c.Id));
        Assert.All(cards, c => Assert.Equal("h3", c.QuerySelector(".session-head > .item-title")!.TagName.ToLowerInvariant()));
        Assert.Equal([$"/sessions/{early}/run", $"/sessions/{late}/run"], cards.Select(c => c.QuerySelector("a.run-chip")!.GetAttribute("href")));
        Assert.Equal($"/sessions/{early}", cards[0].QuerySelector("a.stretched")!.GetAttribute("href"));
        Assert.Null(block.QuerySelector("p.muted"));
        Assert.Null(block.QuerySelector(".day-sep"));
        var start = block.QuerySelector(".btn-row a[data-new-session]")!;
        Assert.Equal("Faire une séance", start.TextContent.Trim());
        Assert.Equal("btn", start.ClassName);
        Assert.Equal("/sessions/choose", start.GetAttribute("href"));
        var plan = block.QuerySelector(".btn-row a[href='/sessions/plan/kind']")!;
        Assert.Equal("Planifier une séance", plan.TextContent.Trim());
        Assert.Equal("btn", plan.ClassName);
        Assert.Equal(["/sessions/choose", "/sessions/plan/kind"], block.QuerySelectorAll(".btn-row a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task With_no_plan_today_the_next_plan_comes_under_its_day_without_Lancer_and_Faire_une_seance_is_primary()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "knee-push-up", Today.AddDays(5), "10:00");
        var next = await Plan(browser, "ring-row", Today.AddDays(2), "10:00");

        var response = await browser.Get("/");
        Assert.True(response.IsSuccessStatusCode);
        var block = Block(await response.ReadHtml());

        Assert.Equal("Rien de prévu aujourd’hui.", block.QuerySelector("p.muted")!.TextContent);
        Assert.Single(block.QuerySelectorAll("li.day-sep"));
        Assert.Equal([$"session-{next}"], block.QuerySelectorAll("li.card").Select(c => c.Id));
        Assert.Null(block.QuerySelector("a.run-chip"));
        Assert.Equal("btn btn-primary", block.QuerySelector(".btn-row a[data-new-session]")!.ClassName);
        Assert.Equal(["/sessions/choose", "/sessions/plan/kind"], block.QuerySelectorAll(".btn-row a").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Faire une séance", "Planifier une séance"], block.QuerySelectorAll(".btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal("btn", block.QuerySelector(".btn-row a[href='/sessions/plan/kind']")!.ClassName);
    }

    [Fact]
    public async Task With_no_plan_at_all_one_sentence_says_so_and_a_plan_of_a_past_day_is_not_shown()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "ring-row", Today, "10:00");
        _app.Time.Advance(TimeSpan.FromDays(1));
        browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/");
        Assert.True(response.IsSuccessStatusCode);
        var block = Block(await response.ReadHtml());

        Assert.Equal("Rien de prévu.", block.QuerySelector("p.muted")!.TextContent);
        Assert.Empty(block.QuerySelectorAll("li.card"));
        Assert.Equal("btn btn-primary", block.QuerySelector(".btn-row a[data-new-session]")!.ClassName);
        Assert.Equal(["Faire une séance", "Planifier une séance"], block.QuerySelectorAll(".btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal("btn", block.QuerySelector(".btn-row a[href='/sessions/plan/kind']")!.ClassName);
    }
}
