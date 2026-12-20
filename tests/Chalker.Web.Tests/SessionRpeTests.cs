using System.Globalization;
using System.Net;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #391, ADR 0037: rate the effort of a session.
public class SessionRpeTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task A_card_asks_for_the_rating_of_a_session_of_today_or_yesterday(int age, bool asks)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today.AddDays(-age));

        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main li.session-fold")!;

        // #558: the chip of the band, with its flame, opens the rating on its own page; the session's page has the same.
        var chip = card.QuerySelector(".score-band a.rpe-ask-chip");
        Assert.Equal(asks, chip is not null);
        Assert.Null(card.QuerySelector(".score-band .rpe-chip"));
        Assert.Null(card.QuerySelector("details"));
        var id = card.Id!["session-".Length..];
        if (asks)
        {
            Assert.Equal($"/sessions/{id}/rpe", chip!.GetAttribute("href"));
            Assert.Equal("RPE", chip.TextContent);
        }

        var page = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Equal(asks, page.QuerySelector("main .score-band a.rpe-ask-chip") is not null);
    }

    [Fact]
    public async Task A_rating_given_from_the_card_shows_on_it_and_can_be_changed_and_erased()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today));

        var rated = await Rate(browser, id, "6");

        Assert.Equal($"/sessions/{id}", rated.Headers.Location!.OriginalString);
        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector($"#session-{id}")!;
        Assert.Equal("RPE 6 · Assez difficile", card.QuerySelector(".score-band .rpe-chip.rpe-6")!.TextContent);
        Assert.Null(card.QuerySelector(".score-band .rpe-ask-chip"));
        Assert.Equal("RPE 6 · Assez difficile", (await (await browser.Get($"/sessions/{id}")).ReadHtml()).QuerySelector("main .score-band .rpe-chip.rpe-6")!.TextContent);
        var editing = await (await browser.Get($"/sessions/{id}/edit?form=full")).ReadHtml();
        Assert.Equal("6", editing.QuerySelector("form#session-form input[name='Rpe'][checked]")!.GetAttribute("value"));

        await Rate(browser, id, "");

        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .score-band .rpe-chip"));
    }

    [Theory]
    [InlineData("8", "RPE 8 · Difficile")]
    [InlineData("11", null)]
    public async Task The_session_form_saves_a_rating_of_the_scale_only(string posted, string? shown)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Log(browser, Today, ("Rpe", posted));

        var page = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(shown, page.QuerySelector("main .score-band .rpe-chip")?.TextContent);
    }

    [Fact]
    public async Task A_plan_is_not_rated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today.AddDays(1), ("Rpe", "5")));

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/sessions/{id}/rpe")).StatusCode);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .score-band"));
    }

    [Fact]
    public async Task Another_athletes_session_is_not_rated()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("rpe-athlete-a", "A"));
        var id = Html.SessionId(await Log(other, Today));
        var me = await _app.SignedInBrowser(StubUser.Member("rpe-athlete-b", "B"));
        var token = await me.AntiforgeryToken("/sessions/new");

        Assert.Equal(HttpStatusCode.NotFound, (await me.Get($"/sessions/{id}/rpe")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await me.Post($"/sessions/{id}/rpe", token, ("Rpe", "3"))).StatusCode);
        Assert.Empty((await (await other.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .score-band .rpe-chip"));
    }

    [Fact]
    public async Task A_rating_made_from_an_older_state_changes_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today));
        var before = await (await browser.Get($"/sessions/{id}/rpe")).ReadHtml();
        var version = before.QuerySelector("input[name='Version']")!.GetAttribute("value")!;
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        await Rate(browser, id, "4");

        var token = await browser.AntiforgeryToken($"/sessions/{id}/rpe");
        var page = await (await browser.Post($"/sessions/{id}/rpe", token, ("Rpe", "9"), ("Version", version))).ReadHtml();

        Assert.NotNull(page.QuerySelector("main .alert-warn"));
        Assert.Equal("RPE 4 · Assez facile", (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main .score-band .rpe-chip")!.TextContent);
    }

    private static async Task<HttpResponseMessage> Rate(HttpClient browser, string id, string rpe)
    {
        var token = await browser.AntiforgeryToken($"/sessions/{id}/rpe");
        var response = await browser.Post($"/sessions/{id}/rpe", token, ("Rpe", rpe));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private async Task<string> Log(HttpClient browser, DateOnly date, params (string, string)[] more)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await browser.AntiforgeryToken("/sessions/new");
        var response = await browser.Post("/sessions/new", token,
            [("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"), .. more]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }
}
