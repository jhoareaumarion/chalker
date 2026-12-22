using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #906, ADR 0061 section 3: type or correct the duration of a done session. The watch's offer is in WatchBlockTests, the
// run's end in RunSessionTests.
public class SessionDurationTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task The_duration_typed_on_its_page_is_kept_as_typed_and_counts_in_the_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today, ("Rpe", "7")));
        await Execute($"update sessions set duration_seconds = 3000, duration_source = 'run' where id = '{id}'");

        // The card of « Noter l'effort » says what counts, and the page of the wheel opens on it.
        var card = (await (await browser.Get($"/sessions/{id}/rpe")).ReadHtml()).QuerySelector("[data-duration-card]")!;
        Assert.Equal("50", card.QuerySelector("[data-duration-minutes]")!.TextContent);
        Assert.Equal("· durée de la séance lancée", card.QuerySelector("[data-duration-source]")!.TextContent);
        Assert.Equal($"/sessions/{id}/duration", card.QuerySelector("a.btn")!.GetAttribute("href"));
        var page = await (await browser.Get($"/sessions/{id}/duration")).ReadHtml();
        Assert.Equal("50", page.QuerySelector("#duration")!.GetAttribute("value"));
        Assert.NotNull(page.QuerySelector("[data-wheel=duration]"));
        Assert.Equal(["30", "45", "60", "75", "90"], page.QuerySelectorAll(".duration-tiles label").Select(l => l.TextContent));

        var saved = await Type(browser, id, "55");

        Assert.Equal(($"/sessions/{id}/rpe", "55 typed"), (saved.Headers.Location!.OriginalString, await Stored(id)));
        var effort = (await (await browser.Get($"/sessions/{id}")).ReadHtml()).QuerySelector("#effort")!;
        Assert.Equal("385", effort.QuerySelector(".watch-big")!.TextContent);
        Assert.Equal("RPE 7 × 55 min · durée saisie", effort.QuerySelector("dd.hint")!.TextContent);
        Assert.Equal("55", (await (await browser.Get($"/sessions/{id}/duration")).ReadHtml()).QuerySelector("#duration")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_session_without_a_duration_can_be_given_one_and_the_wheel_opens_on_an_hour()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today));

        var card = (await (await browser.Get($"/sessions/{id}/rpe")).ReadHtml()).QuerySelector("[data-duration-card]")!;
        Assert.Equal("Pas de durée. Sans elle, pas de charge.", card.QuerySelector("[data-duration-none]")!.TextContent);
        Assert.Equal("Ajouter la durée", card.QuerySelector("a.btn")!.TextContent.Trim());
        Assert.Equal("60", (await (await browser.Get($"/sessions/{id}/duration")).ReadHtml()).QuerySelector("#duration")!.GetAttribute("value"));

        await Type(browser, id, "40");

        Assert.Equal("40 typed", await Stored(id));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("241")]
    [InlineData("-5")]
    [InlineData("une heure")]
    [InlineData("")]
    public async Task A_duration_out_of_the_wheel_is_refused_and_nothing_changes(string minutes)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today));

        var refused = await Type(browser, id, minutes);

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("Indique une durée de 1 à 240 min.", (await refused.ReadHtml()).QuerySelector(".error-msg")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("none ", await Stored(id));
    }

    [Fact]
    public async Task A_plan_has_no_duration()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today.AddDays(1)));
        var token = await browser.AntiforgeryToken("/sessions/new");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/sessions/{id}/duration")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Post($"/sessions/{id}/duration", token, ("Minutes", "50"))).StatusCode);
        Assert.Equal("none ", await Stored(id));
    }

    [Fact]
    public async Task Only_the_owner_reaches_the_duration_of_a_session() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var id = Html.SessionId(await Log(athleteA, Today));
            await Type(athleteA, id, "45");
            var path = $"/sessions/{id}/duration";
            return new IsolationCase(
                [(HttpMethod.Get, path), (HttpMethod.Post, path)],
                async owner =>
                {
                    Assert.Equal(HttpStatusCode.OK, (await owner.Get(path)).StatusCode);
                    Assert.Equal("45 typed", await Stored(id));
                });
        });

    // A session changed since the form was made is not overwritten (ADR 0025).
    [Fact]
    public async Task A_duration_typed_from_an_older_state_changes_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today));
        var old = (await (await browser.Get($"/sessions/{id}/duration")).ReadHtml()).QuerySelector("input[name=Version]")!.GetAttribute("value")!;
        await Type(browser, id, "45");

        var late = await browser.Post($"/sessions/{id}/duration", await browser.AntiforgeryToken($"/sessions/{id}/duration"), ("Minutes", "70"), ("Version", old));

        Assert.Equal(HttpStatusCode.OK, late.StatusCode);
        Assert.Equal("45 typed", await Stored(id));
    }

    // The correction: the minutes typed on its page of the wheel go with the form, and a save that carries none keeps the duration.
    [Fact]
    public async Task The_correction_shows_the_card_and_saves_the_duration_it_was_given()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today, ("Rpe", "6")));
        await Execute($"update sessions set duration_seconds = 3000, duration_source = 'run' where id = '{id}'");
        var page = await (await browser.Get($"/sessions/{id}/edit")).ReadHtml();

        Assert.Equal("50", page.QuerySelector("#steps-form [data-step=end] [data-duration-card] [data-duration-minutes]")!.TextContent);
        Assert.NotNull(page.QuerySelector("#steps-form [data-step=duration] [data-wheel=edit-duration-field]"));
        Assert.NotNull(page.QuerySelector("#steps-form input[name=DurationMinutes]"));

        var token = page.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var version = page.QuerySelector("input[name=Version]")!.GetAttribute("value")!;
        var saved = System.Text.Json.JsonElement.Parse(page.QuerySelector("#steps-form")!.GetAttribute("data-session")!);
        (string, string)[] fields =
        [
            ("Date", saved.GetProperty("date").GetString()!), ("Rpe", "6"), ("Version", version), ("Steps", "{\"parts\":[]}"),
            .. saved.GetProperty("parts")[0].GetProperty("fields").EnumerateArray().Select(f => ($"Parts[0].{f[0].GetString()}", f[1].GetString()!)),
        ];

        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var unchanged = await browser.Post($"/sessions/{id}/edit", token, [.. fields, ("DurationMinutes", "")]);
        Assert.Equal(HttpStatusCode.Redirect, unchanged.StatusCode);
        Assert.Equal("50 run", await Stored(id));
        _app.Time.Advance(TimeSpan.FromSeconds(1));

        var again = (await (await browser.Get($"/sessions/{id}/edit")).ReadHtml()).QuerySelector("input[name=Version]")!.GetAttribute("value")!;
        var corrected = await browser.Post($"/sessions/{id}/edit", token, [.. fields.Where(f => f.Item1 != "Version"), ("Version", again), ("DurationMinutes", "65")]);
        Assert.Equal(HttpStatusCode.Redirect, corrected.StatusCode);
        Assert.Equal("65 typed", await Stored(id));
    }

    [Fact]
    public async Task A_plan_corrected_has_no_duration_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Html.SessionId(await Log(browser, Today.AddDays(2)));

        var page = await (await browser.Get($"/sessions/{id}/edit")).ReadHtml();

        Assert.Null(page.QuerySelector("[data-duration-card]"));
        Assert.Null(page.QuerySelector("input[name=DurationMinutes]"));
    }

    private async Task<HttpResponseMessage> Type(HttpClient browser, string id, string minutes)
    {
        // The state of a session is its last change: the clock of the tests must have moved on.
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return await browser.Post($"/sessions/{id}/duration", await browser.AntiforgeryToken($"/sessions/{id}/duration"), ("Minutes", minutes));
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

    private async Task<string> Stored(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var session = Guid.Parse(id);
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQuery<string>($"select concat(coalesce((duration_seconds / 60)::text, 'none'), ' ', coalesce(duration_source, '')) as \"Value\" from sessions where id = {session}")
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task Execute(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }
}
