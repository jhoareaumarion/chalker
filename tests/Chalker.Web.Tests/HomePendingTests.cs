using System.Globalization;
using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #611, ADR 0048: the En attente block of the home page.
public class HomePendingTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-wait]");

    private async Task<string> Log(HttpClient browser, DateOnly date)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await browser.AntiforgeryToken("/sessions/new");
        var response = await browser.Post("/sessions/new", token,
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Html.SessionId(response.Headers.Location!.OriginalString);
    }

    private static async Task<string> Plan(HttpClient browser, string skill, DateOnly date)
    {
        var saved = await browser.Post($"/sessions/plan?skill={skill}", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T10:00"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        return Html.SessionId(saved.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task With_nothing_waiting_the_block_is_hidden_and_holds_no_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today.AddDays(-2));

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.True(block.HasAttribute("hidden"));
        Assert.Empty(block.QuerySelectorAll("li.card:not([hidden])"));
    }

    [Fact]
    public async Task A_session_to_rate_is_its_list_card_with_a_full_width_button_to_the_rating_page_until_rated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, Today.AddDays(-1));
        await Log(browser, Today.AddDays(-3));

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.False(block.HasAttribute("hidden"));
        var card = Assert.Single(block.QuerySelectorAll("li.card.session-fold"));
        Assert.Equal($"session-{id}", card.Id);
        Assert.Equal("h3", card.QuerySelector(".session-head > .item-title")!.TagName.ToLowerInvariant());
        Assert.Single(block.QuerySelectorAll("li.day-sep"));
        Assert.Null(card.QuerySelector(".rpe-ask-chip"));
        var button = card.QuerySelector("a.btn.btn-rpe")!;
        Assert.Equal($"/sessions/{id}/rpe", button.GetAttribute("href"));
        Assert.Equal("Noter l’effort", button.TextContent.Trim());
        Assert.Contains("#i-flame", button.QuerySelector("use")!.GetAttribute("href"));

        // The sessions list keeps its chip and has no button.
        var list = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector($"#session-{id}")!;
        Assert.NotNull(list.QuerySelector(".rpe-ask-chip"));
        Assert.Null(list.QuerySelector(".btn-rpe"));

        var token = await browser.AntiforgeryToken($"/sessions/{id}/rpe");
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post($"/sessions/{id}/rpe", token, ("Rpe", "6"))).StatusCode);
        Assert.True(Block(await (await browser.Get("/")).ReadHtml())!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task A_plan_of_a_past_day_is_a_line_to_its_edit_page_newest_first_and_a_plan_of_today_is_not()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var older = await Plan(browser, "ring-row", Today);
        var newer = await Plan(browser, "knee-push-up", Today.AddDays(3));
        _app.Time.Advance(TimeSpan.FromDays(5));
        browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "ring-row", Today);

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.False(block.HasAttribute("hidden"));
        var links = block.QuerySelectorAll("a.row-title[href*='/edit']");
        Assert.Equal([$"/sessions/{newer}/edit", $"/sessions/{older}/edit"], links.Select(l => l.GetAttribute("href")));
        Assert.Contains(", à valider", links[0].ParentElement!.QuerySelector(".muted")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_outbox_line_is_hidden_for_the_script_to_show_and_the_block_too_when_it_is_alone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.True(block.HasAttribute("hidden"));
        var line = block.QuerySelector("li[data-pending-outbox]")!;
        Assert.True(line.HasAttribute("hidden"));
        Assert.Equal("/outbox", line.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("1 saisie à envoyer", line.QuerySelector("a")!.GetAttribute("data-one"));
    }
}
