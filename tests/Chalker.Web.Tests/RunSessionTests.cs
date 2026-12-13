using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #265, ADR 0032: do a planned session part by part.
public sealed class RunSessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    [Fact]
    public async Task A_plan_of_today_offers_to_run_it_and_the_page_holds_every_step()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, LocalNow.AddMinutes(1));

        var list = await (await browser.Get("/sessions")).ReadHtml();
        var run = $"/sessions/{Html.SessionId(card)}/run";
        Assert.NotNull(list.QuerySelector($"a[href='{run}']"));

        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal(["Libre A"], page.QuerySelectorAll("[data-part]").Select(p => p.GetAttribute("data-title")));
        var step = Assert.Single(page.QuerySelectorAll("[data-step]"));
        Assert.Equal(("free", "Mobilité"), (step.GetAttribute("data-kind"), step.GetAttribute("data-detail")));
        Assert.Equal($"/sessions/{Html.SessionId(card)}/edit", page.QuerySelector("#run-plan .actionbar a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task A_done_session_and_a_plan_of_a_later_day_are_not_run()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        foreach (var at in new[] { LocalNow.AddDays(-1), LocalNow.AddDays(2) })
        {
            var card = await Save(browser, at);
            var response = await browser.Get($"/sessions/{Html.SessionId(card)}/run");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(card, response.Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task Only_my_own_session_can_be_run() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var card = await Save(athleteA, LocalNow.AddMinutes(1));
            var run = $"/sessions/{Html.SessionId(card)}/run";
            return new IsolationCase(
                [(HttpMethod.Get, run), (HttpMethod.Post, run)],
                async owner => Assert.Single((await (await owner.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold.planned")));
        });

    // #266: the sets done are saved, under the rules of the session form, on the real database.
    [Fact]
    public async Task Validating_a_run_saves_what_was_done()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var started = _app.Time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

        var changed = await browser.Post(run, token, ("version", "1"), ("results[0].Step", "0"), ("results[0].Reps", "10"));
        Assert.EndsWith("problem=changed", changed.Headers.Location!.OriginalString, StringComparison.Ordinal);
        var nothing = await browser.Post(run, token, ("version", version));
        Assert.EndsWith("problem=empty", nothing.Headers.Location!.OriginalString, StringComparison.Ordinal);

        // Two rounds of two steps with a rest between: the second round's set is step 2.
        var saved = await browser.Post(run, token, ("version", version), ("startedAt", started),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "17.5"),
            ("results[1].Step", "2"), ("results[1].Reps", "12"), ("results[1].Load", "20"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Empty(list.QuerySelectorAll("li.session-fold.planned"));
        var card = list.QuerySelector("li.session-fold")!.TextContent;
        Assert.Contains("17,5", card, StringComparison.Ordinal);
        Assert.Contains("10", card, StringComparison.Ordinal);
    }

    // #267.
    [Fact]
    public async Task The_countdown_chosen_in_the_profile_is_the_one_of_the_run()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Renfo(browser);
        Assert.Equal("3", (await (await browser.Get(run)).ReadHtml()).QuerySelector("#run")!.GetAttribute("data-countdown"));

        var token = await browser.AntiforgeryToken("/profile");
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile?handler=Run", token, ("Countdown", "4"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/profile?handler=Run", token, ("Countdown", "5"))).StatusCode);

        Assert.Equal("5", (await (await browser.Get(run)).ReadHtml()).QuerySelector("#run")!.GetAttribute("data-countdown"));
        Assert.True((await (await browser.Get("/profile")).ReadHtml()).QuerySelector("#cd-5")!.HasAttribute("checked"));
    }

    // A rest may be written without its time: it is still a rest, not a set to validate.
    [Fact]
    public async Task A_rest_without_a_time_is_a_rest()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Renfo(browser, restTime: "");

        var page = await (await browser.Get(run)).ReadHtml();

        Assert.Equal(["set", "rest", "set"], page.QuerySelectorAll("[data-step]").Select(s => s.GetAttribute("data-kind")));
    }

    /// <summary>A plan of a Renfo part done twice: a set of 12 at 20 kg, then a rest.</summary>
    private async Task<(string Run, string Version, string Token)> Renfo(HttpClient browser, string restTime = "1:00")
    {
        string press, rest;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
            rest = (await db.Movements.SingleAsync(m => m.NameKey == "rest", TestContext.Current.CancellationToken)).Id.ToString();
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "accessory"), ("Parts[0].Times", "2"),
            ("Parts[0].Movements[0]", press), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "20"),
            ("Parts[0].Movements[1]", rest), ("Parts[0].Reps[1]", restTime));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }

    /// <summary>Saves a session and returns the address of its card; a time to come makes it a plan.</summary>
    private static async Task<string> Save(HttpClient browser, DateTime at)
    {
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Mobilité"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }
}
