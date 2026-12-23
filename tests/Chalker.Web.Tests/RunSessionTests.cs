using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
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
        Assert.Equal(["Libre A"], page.QuerySelectorAll("li[data-part]").Select(p => p.GetAttribute("data-title")));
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
        Assert.Contains("modifiée", (await changed.ReadHtml()).QuerySelector(".error-msg")!.TextContent, StringComparison.Ordinal);
        var nothing = await browser.Post(run, token, ("version", version));
        Assert.Contains("Rien n’est fait", (await nothing.ReadHtml()).QuerySelector(".error-msg")!.TextContent, StringComparison.Ordinal);

        // Two rounds of two steps with a rest between: the second round's set is step 2.
        var quit = (await (await browser.Get(run)).ReadHtml()).QuerySelector("a[data-quit]")!.GetAttribute("href");
        var saved = await browser.Post(run, token, ("version", version), ("startedAt", started),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "17.5"),
            ("results[1].Step", "2"), ("results[1].Reps", "12"), ("results[1].Load", "20"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        // Finishing, like quitting, lands on the page of the session (#558).
        var page = run[..^"/run".Length];
        Assert.Equal(page, quit);
        Assert.Equal(page, saved.Headers.Location!.OriginalString);

        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Empty(list.QuerySelectorAll("li.session-fold.planned"));
        var card = (await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml()).QuerySelector("main")!.TextContent;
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
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile/run", token, ("Countdown", "4"), ("PartRest", "120"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/profile/run", token, ("Countdown", "5"), ("PartRest", "300"))).StatusCode);

        Assert.Equal("5", (await (await browser.Get(run)).ReadHtml()).QuerySelector("#run")!.GetAttribute("data-countdown"));
        var profile = await (await browser.Get("/profile/run")).ReadHtml();
        Assert.True(profile.QuerySelector("#cd-5")!.HasAttribute("checked"));
        Assert.True(profile.QuerySelector("#pr-300")!.HasAttribute("checked"));
        // #332: a rest that is not offered changes nothing.
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile/run", token, ("Countdown", "3"), ("PartRest", "90"))).StatusCode);
        Assert.True((await (await browser.Get("/profile/run")).ReadHtml()).QuerySelector("#cd-5")!.HasAttribute("checked"));
    }

    // #333: the plates of a barbell load, for the athlete's bar.
    [Fact]
    public async Task A_barbell_run_says_its_plates_following_the_bar_of_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        string row;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            row = (await db.Movements.SingleAsync(m => m.NameKey == "barbell row", TestContext.Current.CancellationToken)).Id.ToString();
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "accessory"),
            ("Parts[0].Movements[0]", row), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "70"));
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";

        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("true", page.QuerySelector("[data-step]")!.GetAttribute("data-barbell"));
        // #340: the bar has its own tile, apart from its plates; without the script, those of the profile's bar alone.
        Assert.Equal(["1 × Barre 20 kg"], Lines(page, "#run-plan [data-equipment] .gear-bar .gear-name"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 5 kg 1 par côté"], Lines(page, "#run-plan [data-equipment] .gears .gear"));
        Assert.Null(page.QuerySelector("#run-plan [data-equipment] [data-do=bar]"));
        // With it, one of each bar, that of the profile shown, and the way to change it.
        Assert.Equal(["10", "15", "20"], page.QuerySelectorAll("#run-bars input").Select(i => i.GetAttribute("value")));
        Assert.Equal("20", page.QuerySelector("#run-bars input[checked]")!.GetAttribute("value"));
        Assert.Equal(["1 × Barre 20 kg"], Lines(page, "#run-start .gear-bar .gear-name:not([hidden])"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 5 kg 1 par côté"], Lines(page, "#run-start [data-plates-of]:not([hidden]) .gear"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 5 kg 1 par côté", "2 × 2,5 kg 1 par côté"], Lines(page, "#run-start [data-plates-of='15'][hidden] .gear"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 10 kg 1 par côté"], Lines(page, "#run-start [data-plates-of='10'][hidden] .gear"));
        // #715: the tiles of the part, for the rest before it, one of each bar.
        Assert.Equal(["1 × Barre 15 kg"], Lines(page, "[data-part-tiles] .gear-bar .gear-name[data-bar='15']"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 5 kg 1 par côté", "2 × 2,5 kg 1 par côté"], Lines(page, "[data-part-tiles] [data-plates-of='15'] .gear"));
        Assert.Empty(page.QuerySelectorAll("[data-part-tiles] [data-do=bar], [data-part-tiles] input, [data-part-tiles] [id]"));
        Assert.Equal("20", page.QuerySelector("#run")!.GetAttribute("data-bar-kg"));
        Assert.Equal(("20 + 5 par côté", "Barre seule", "20 + 10 par côté"), (Loading(page, "70"), Loading(page, "20"), Loading(page, "70", "10")));

        var token = await browser.AntiforgeryToken("/profile");
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile/run", token, ("Countdown", "3"), ("PartRest", "120"), ("Bar", "12"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/profile/run", token, ("Countdown", "3"), ("PartRest", "120"), ("Bar", "10"))).StatusCode);
        Assert.True((await (await browser.Get("/profile/run")).ReadHtml()).QuerySelector("#bar-10")!.HasAttribute("checked"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/profile/run", token, ("Countdown", "3"), ("PartRest", "120"), ("Bar", "15"))).StatusCode);
        Assert.True((await (await browser.Get("/profile/run")).ReadHtml()).QuerySelector("#bar-15")!.HasAttribute("checked"));

        page = await (await browser.Get(run)).ReadHtml();
        // 27,5 kg a side on a 15 kg bar.
        Assert.Equal(["1 × Barre 15 kg"], Lines(page, "#run-start .gear-bar .gear-name:not([hidden])"));
        Assert.Equal(["2 × 20 kg 1 par côté", "2 × 5 kg 1 par côté", "2 × 2,5 kg 1 par côté"], Lines(page, "#run-start [data-plates-of]:not([hidden]) .gear"));
        Assert.Equal("20 + 5 + 2,5 par côté", Loading(page, "70", "15"));

        static IEnumerable<string> Lines(IParentNode page, string selector) => page.QuerySelectorAll(selector).Select(e => e.TextContent);
        static string? Loading(IParentNode page, string load, string bar = "20") =>
            JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, JsonElement>>>(page.QuerySelector("#run")!.GetAttribute("data-plates")!)![bar].GetValueOrDefault(load).GetProperty("t").GetString();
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

    // #269: what waited on the phone is applied once, and a refusal is never taken for a success.
    [Fact]
    public async Task A_run_sent_by_the_outbox_is_applied_or_refused_with_its_reason()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var operation = Guid.NewGuid();

        var refused = await Replay(browser, run, token, Guid.NewGuid(), "1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        var applied = await Replay(browser, run, token, operation, version);
        Assert.Equal(HttpStatusCode.NoContent, applied.StatusCode);
        Assert.StartsWith("/sessions", Assert.Single(applied.Headers.GetValues("Chalker-Location")), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await Replay(browser, run, token, operation, version)).StatusCode);
        // Validated in the meantime: the athlete is told, and what was done is not dropped in silence.
        var late = await Replay(browser, run, token, Guid.NewGuid(), version);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, late.StatusCode);
        Assert.Contains("déjà été validée", (await late.ReadHtml()).QuerySelector(".error-msg")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plan_that_can_be_run_today_is_kept_for_offline()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Renfo(browser);

        var pages = await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains(run, pages, StringComparison.Ordinal);
    }

    // #295
    [Fact]
    public async Task A_planned_renfo_lists_its_equipment_before_the_start_with_and_without_the_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Renfo(browser);

        var page = await (await browser.Get(run)).ReadHtml();

        foreach (var view in new[] { "#run-plan", "#run-start" })
        {
            // #340: as a tile, with its drawing.
            var tile = Assert.Single(page.QuerySelectorAll($"{view} [data-equipment] .gear"));
            Assert.Equal("1 × 20 kg DB", tile.TextContent);
            Assert.NotNull(tile.QuerySelector("svg.lift-picto"));
        }
    }

    // #322
    [Fact]
    public async Task What_was_planned_is_kept_next_to_what_was_done_and_goes_with_the_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, _) = await Renfo(browser);

        await browser.Post(run, await browser.AntiforgeryToken(run), ("version", version), ("results[0].Step", "0"), ("results[0].Reps", "9"), ("results[0].Load", "17.5"));

        Assert.Equal(["12 20.00", "12 20.00"], await Sets("SELECT concat(reps, ' ', load_kg) AS \"Value\" FROM planned_sets ORDER BY position"));
        var session = run.Split('/')[2];
        await browser.Post($"/sessions/{session}/delete", await browser.AntiforgeryToken($"/sessions/{session}/delete"));
        Assert.Empty(await Sets("SELECT concat(reps, ' ', load_kg) AS \"Value\" FROM planned_sets"));
    }

    // #897, ADR 0061: the end comes from the phone, so a late save from the outbox does not lengthen the run.
    [Fact]
    public async Task A_run_keeps_the_time_from_its_start_to_the_end_taken_on_the_phone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();

        // Started 50 minutes ago, ended 5 minutes ago, saved now.
        await browser.Post(run, token, ("version", version), ("startedAt", (now - 3_000_000).ToString(CultureInfo.InvariantCulture)),
            ("endedAt", (now - 300_000).ToString(CultureInfo.InvariantCulture)), ("results[0].Step", "0"), ("results[0].Reps", "9"));

        Assert.Equal(["2700 run"], await Sets("SELECT concat(duration_seconds, ' ', duration_source) AS \"Value\" FROM sessions"));
    }

    [Fact]
    public async Task A_run_without_an_end_has_no_duration()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();

        await browser.Post(run, token, ("version", version), ("startedAt", (now - 3_000_000).ToString(CultureInfo.InvariantCulture)), ("results[0].Step", "0"), ("results[0].Reps", "9"));

        Assert.Equal(["none"], await Sets("SELECT coalesce(duration_seconds::text, 'none') AS \"Value\" FROM sessions"));
    }

    // #906: the minutes typed at the end of the run are the session's, and the run's time never overwrites them.
    [Fact]
    public async Task A_duration_typed_at_the_end_of_the_run_is_kept_instead_of_the_runs_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.NotNull(page.QuerySelector("#run-end #run-duration-card"));
        Assert.NotNull(page.QuerySelector("#run-duration [data-wheel=run-duration-field]"));
        Assert.Equal("durationMinutes", page.QuerySelector("#run-typed")!.GetAttribute("name"));
        var now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();

        await browser.Post(run, token, ("version", version), ("startedAt", (now - 3_000_000).ToString(CultureInfo.InvariantCulture)),
            ("endedAt", (now - 300_000).ToString(CultureInfo.InvariantCulture)), ("durationMinutes", "55"), ("results[0].Step", "0"), ("results[0].Reps", "9"));

        Assert.Equal(["3300 typed"], await Sets("SELECT concat(duration_seconds, ' ', duration_source) AS \"Value\" FROM sessions"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("241")]
    public async Task A_duration_out_of_the_wheel_at_the_end_of_the_run_leaves_the_runs_time(string minutes)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Renfo(browser);
        var now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();

        await browser.Post(run, token, ("version", version), ("startedAt", (now - 3_000_000).ToString(CultureInfo.InvariantCulture)),
            ("endedAt", (now - 300_000).ToString(CultureInfo.InvariantCulture)), ("durationMinutes", minutes), ("results[0].Step", "0"), ("results[0].Reps", "9"));

        Assert.Equal(["2700 run"], await Sets("SELECT concat(duration_seconds, ' ', duration_source) AS \"Value\" FROM sessions"));
    }

    private async Task<List<string>> Sets(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<string>(sql).ToListAsync(TestContext.Current.CancellationToken);
    }

    // #319
    [Fact]
    public async Task A_load_held_in_each_hand_reads_twice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Renfo(browser, pair: true);

        var page = await (await browser.Get(run)).ReadHtml();

        var step = page.QuerySelector("[data-step]")!;
        Assert.Equal(("20", "true"), (step.GetAttribute("data-load"), step.GetAttribute("data-pair")));
        Assert.Contains("2 × 20 kg", step.TextContent, StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> Replay(HttpClient browser, string run, string token, Guid operation, string version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(run, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", token), new("Operation", operation.ToString()), new("version", version),
                new("results[0].Step", "0"), new("results[0].Reps", "12"), new("results[0].Load", "20"),
            ]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>A plan of a Renfo part done twice: a set of 12 at 20 kg, then a rest.</summary>
    private async Task<(string Run, string Version, string Token)> Renfo(HttpClient browser, string restTime = "1:00", bool pair = false)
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
            ("Parts[0].Qty[0].Pair", pair ? "true" : "false"),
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
