using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #558: a session of the list opens on a page of its own.
public class SessionPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    // Everything the open card showed, laid out as in the mockup, the score once.
    [Fact]
    public async Task The_page_shows_the_whole_session_with_its_score_once_and_its_actions()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var token = await browser.AntiforgeryToken("/sessions/new");
        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Notes", "Genou gauche"), ("Rpe", "7"),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "100"), ("Parts[0].Note", "Pause en bas"),
            ("Parts[1].Type", "amrap"), ("Parts[1].DurationMin", "12"), ("Parts[1].Description", "10 pull-ups"), ("Parts[1].Rounds", "5"), ("Parts[1].ExtraReps", "12"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var address = saved.Headers.Location!.OriginalString;
        var id = Html.SessionId(address);

        var page = await (await browser.Get(address)).ReadHtml();

        Assert.Equal("Force 10′ + AMRAP 12′", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Jeu. 3 déc. 2026", page.QuerySelector("main .stack-sm p")!.TextContent);
        Assert.Equal("Genou gauche", page.QuerySelector("main .stack-sm .prewrap")!.TextContent);
        // The score appears once, in the band, with the effort; the parts carry none of their own.
        Assert.Equal(["FORCE 10′", "AMRAP 12′"], page.QuerySelectorAll("main .score-band .score-kind").Select(k => k.TextContent.ToUpperInvariant()));
        Assert.Equal(["Back squat 100 kg", "5t + 12"], page.QuerySelectorAll("main .score-band .score-hero .num").Select(n => n.TextContent));
        // The rating is in « Effort », not in the band (#899).
        Assert.Null(page.QuerySelector("main .score-band .rpe-chip"));
        Assert.Equal("RPE 7 Assez difficile", page.QuerySelector("main #effort .effort-rpe")!.TextContent);
        Assert.Empty(page.QuerySelectorAll("main .score, main .session-fold-score"));
        // Each part is a card with its title, its lines and its note; the muscles of the session follow.
        Assert.Equal(["Force 10′", "AMRAP 12′", "Effort"], page.QuerySelectorAll("main section.card h2.part-label").Select(h => h.TextContent));
        Assert.Equal("Note : Pause en bas", page.QuerySelector("main section.card p.muted")!.TextContent);
        Assert.Equal(["10 pull-ups"], page.QuerySelectorAll("main .wod-line").Select(l => l.TextContent));
        Assert.NotNull(page.QuerySelector("main section.lift-anatomy"));
        Assert.NotNull(page.QuerySelector("main section.card .sets-view"));
        // The actions, with the way back to the list at the card of the session.
        Assert.Equal("Modifier", page.QuerySelector($"main .session-head a[href='/sessions/{id}/edit']")!.GetAttribute("aria-label"));
        Assert.Equal(["Refaire un autre jour"], page.QuerySelectorAll("main .btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal($"/sessions#session-{id}", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector("main .rpe-ask-chip"));
    }

    [Fact]
    public async Task A_session_without_effort_asks_for_it_in_the_band()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var done = await browser.Post("/sessions/new", token, ("Date", Today()), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        var doneId = Html.SessionId(done.Headers.Location!.OriginalString);

        var page = await (await browser.Get($"/sessions/{doneId}")).ReadHtml();

        Assert.Equal($"/sessions/{doneId}/rpe", page.QuerySelector("main .score-band a.rpe-ask-chip")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector("main .score-hero"));
        Assert.DoesNotContain(page.QuerySelectorAll("main .btn-row a"), a => a.TextContent.Contains("Valider", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Another_athletes_session_has_no_page()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("page-athlete-a", "A"));
        var saved = await other.Post("/sessions/new", await other.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        var me = await _app.SignedInBrowser(StubUser.Member("page-athlete-b", "B"));

        Assert.Equal(HttpStatusCode.NotFound, (await me.Get(saved.Headers.Location!.OriginalString)).StatusCode);
    }

    // The page is kept on the phone with the list; a new record changes the 1RM pills it shows, so it is fetched again.
    [Fact]
    public async Task The_page_is_kept_for_offline_use_and_fetched_again_when_a_record_changes()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", Today()), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        var address = saved.Headers.Location!.OriginalString;

        var before = await Version(browser, address);

        Assert.False(string.IsNullOrEmpty(before));
        var lift = await LiftId("back squat");
        var recorded = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "100"), ("Date", Today()), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, recorded.StatusCode);
        Assert.NotEqual(before, await Version(browser, address));
    }

    private string Today() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<string?> Version(HttpClient browser, string address)
    {
        using var list = JsonDocument.Parse(await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var entry = list.RootElement.GetProperty("pages").EnumerateArray().Single(p => p.GetProperty("as").GetString() == address && p.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String);
        return entry.GetProperty("version").GetString();
    }

    // #899, #1027: the sections of a done session, the rating and the load in « Effort ». The server hides none: without
    // script the page shows the three, and the tabs are links to them.
    [Fact]
    public async Task A_done_session_has_its_sections_and_an_anchor_bar_that_works_without_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03"), ("Rpe", "7"),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "100"));

        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();

        Assert.Equal([("#seance-contenu", "Contenu"), ("#effort", "Effort"), ("#corps", "Corps")],
            page.QuerySelectorAll("main nav.anchor-bar a").Select(a => (a.GetAttribute("href")!, a.TextContent)));
        foreach (var id in new[] { "seance-contenu", "effort", "corps" })
        {
            Assert.NotNull(page.QuerySelector($"main .anchor-target#{id}"));
        }

        Assert.Empty(page.QuerySelectorAll("#seance-contenu[hidden], #effort[hidden], #corps[hidden]"));
        // Above every tab: the title, the tabs, the date and its icons; the rest of the session is in « Contenu ».
        Assert.Null(page.QuerySelector("#seance-contenu .session-head, #seance-contenu nav, #seance-contenu .bm-defs"));
        Assert.NotNull(page.QuerySelector("#seance-contenu .score-band"));
        Assert.NotNull(page.QuerySelector("#seance-contenu .btn-row"));
        Assert.Null(page.QuerySelector("#effort .bm-defs, #corps .bm-defs"));
        Assert.Equal(1, page.QuerySelectorAll("#contenu").Length);
    }

    [Fact]
    public async Task Without_a_muscle_map_the_body_section_and_its_link_are_left_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();

        Assert.Equal(["#seance-contenu", "#effort"], page.QuerySelectorAll("main nav.anchor-bar a").Select(a => a.GetAttribute("href")));
        Assert.Null(page.QuerySelector("#corps"));
    }

    [Fact]
    public async Task Effort_gives_the_load_with_its_calculation_and_the_source_of_the_duration()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03"), ("Rpe", "7"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        var address = saved.Headers.Location!.OriginalString;
        var id = Html.SessionId(address);

        var without = await (await browser.Get(address)).ReadHtml();
        Assert.Null(without.QuerySelector("#effort .watch-figures"));

        await SetDuration(id, 3000, DurationSource.Run);
        var run = await (await browser.Get(address)).ReadHtml();
        Assert.Equal("350", run.QuerySelector("#effort .watch-big")!.TextContent);
        Assert.Contains("UA", run.QuerySelector("#effort dd")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("RPE 7 × 50 min · durée de la séance lancée", run.QuerySelector("#effort .hint")!.TextContent);

        await SetDuration(id, 3120, DurationSource.Typed);
        var typed = await (await browser.Get(address)).ReadHtml();
        Assert.Equal("364", typed.QuerySelector("#effort .watch-big")!.TextContent);
        Assert.Equal("RPE 7 × 52 min · durée saisie", typed.QuerySelector("#effort .hint")!.TextContent);
        Assert.DoesNotContain("montre", typed.QuerySelector("#effort")!.TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Effort_says_when_the_rating_is_missing_and_gives_no_load_for_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        var address = saved.Headers.Location!.OriginalString;
        await SetDuration(Html.SessionId(address), 3000, DurationSource.Run);

        var page = await (await browser.Get(address)).ReadHtml();

        Assert.Equal("RPE non noté", page.QuerySelector("#effort p.muted")!.TextContent);
        Assert.Null(page.QuerySelector("#effort .watch-figures"));
    }

    // A plan has neither sections nor load.
    [Fact]
    public async Task A_plan_has_no_anchor_bar_and_no_effort()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2099-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();

        Assert.Null(page.QuerySelector("nav.anchor-bar"));
        Assert.Null(page.QuerySelector("#effort"));
    }

    private async Task SetDuration(string id, int seconds, DurationSource source)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(
            "update sessions set duration_seconds = {0}, duration_source = {1} where id = {2}", [seconds, source == DurationSource.Typed ? "typed" : "run", Guid.Parse(id)], TestContext.Current.CancellationToken);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
