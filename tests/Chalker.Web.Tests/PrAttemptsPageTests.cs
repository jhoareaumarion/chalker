using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1013, ADR 0064 section 4: the page « PR à tenter », opened by the tile « Force » of the home page.
public class PrAttemptsPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Every_PR_to_attempt_is_a_card_per_lift_by_largest_gain_whatever_the_date_with_the_rep_counts_the_set_and_a_way_back()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var press = await LiftId("strict press");
        await Record(browser, squat, 1, "105");
        await Record(browser, squat, 3, "95");
        await Record(browser, deadlift, 1, "80");
        await Record(browser, press, 1, "50");
        // Squat: 5 × 95 kg, 1RM ≈ 110 (+4.8 %), 3RM ≈ 100 (+5.3 %, the best, so the one « Prévoir » opens). Deadlift: 5 × 100 kg, 1RM ≈ 115 (+44 %), the oldest set. Press: 3 × 50, +10 %.
        var squatSession = await ForTime(browser, squat, "5", "95", Today.AddDays(-1));
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-10));
        await ForTime(browser, press, "3", "52.5", Today.AddDays(-5));

        var response = await browser.Get("/prs/attempts");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();

        Assert.Equal("PR à tenter", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("/", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        var cards = page.QuerySelectorAll("[data-attempts=card]");
        Assert.Equal(["Deadlift", "Strict press", "Back squat"], cards.Select(c => c.QuerySelector(".row-title")!.TextContent));
        var card = cards[2];
        Assert.Equal($"/lifts/{squat}", card.QuerySelector(".row-title")!.GetAttribute("href"));
        Assert.NotNull(card.QuerySelector("svg.lift-picto"));
        Assert.Equal(["1RM", "3RM"], card.QuerySelectorAll("dt").Select(d => d.TextContent));
        Assert.Equal(["+5\u202f%", "+5\u202f%"], card.QuerySelectorAll("dd.prog-gain").Select(d => d.TextContent));
        Assert.Contains("105\u00a0kg", card.QuerySelector("dd.num")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("110\u00a0kg", card.QuerySelector("dd.num .tag")!.TextContent, StringComparison.Ordinal);
        var source = card.QuerySelector(".row-main > a.muted")!;
        // The abbreviated month may end with a dot (« déc. »): one full stop, not two.
        var day = Today.AddDays(-1).ToString("d MMM", French);
        Assert.Equal($"D’après 5 × 95 kg, For Time du {day}{(day.EndsWith('.') ? "" : ".")}", source.TextContent);
        Assert.Equal(squatSession, source.GetAttribute("href"));
        var plan = card.QuerySelector(".pr-try-actions a.btn")!;
        Assert.Equal("Prévoir", plan.TextContent.Trim());
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=3", plan.GetAttribute("href"));
        Assert.Equal("Ignorer", card.QuerySelector(".pr-try-actions button")!.TextContent);
        Assert.Null(page.QuerySelector("[data-attempts=retest]"));

        // The tile of the home page shows the first card.
        var tile = (await (await browser.Get("/")).ReadHtml()).QuerySelector("li[data-home=prog-force]")!;
        Assert.Equal("Deadlift · 1RM", tile.QuerySelector(".prog-force-main .kpi-sub")!.TextContent.Trim());
        Assert.Equal("/prs/attempts", tile.QuerySelector(".prog-foot a.text-link")!.GetAttribute("href"));
        Assert.Equal("+ 3 autres PR à tenter", tile.QuerySelector(".prog-foot a.text-link")!.TextContent);
    }

    [Fact]
    public async Task A_plan_of_today_or_later_that_holds_the_lift_says_Prevu_and_opens_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));

        var later = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).AddDays(2);
        var plan = await Save(browser, ("Date", later.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "110"));

        var action = (await (await browser.Get("/prs/attempts")).ReadHtml()).QuerySelector("[data-attempts=card] .pr-try-actions a.btn")!;

        Assert.Equal($"Prévu {DateOnly.FromDateTime(later.DateTime).ToString("ddd d", French)}", action.TextContent.Trim());
        Assert.Equal(plan, action.GetAttribute("href"));
    }

    [Fact]
    public async Task Ignorer_hides_the_lift_until_a_higher_estimate_and_the_last_card_sends_back_to_the_home_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Record(browser, squat, 1, "100");
        await Record(browser, squat, 3, "90");
        await Record(browser, deadlift, 1, "80");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-2));
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-3));

        var ignored = await browser.Post($"/prs/attempts?handler=Ignore&id={deadlift}", await browser.AntiforgeryToken("/prs/attempts"));
        Assert.Equal(HttpStatusCode.Redirect, ignored.StatusCode);
        Assert.Equal("/prs/attempts", ignored.Headers.Location!.OriginalString);
        var page = await (await browser.Get("/prs/attempts")).ReadHtml();
        Assert.Equal(["Back squat"], page.QuerySelectorAll("[data-attempts=card] .row-title").Select(c => c.TextContent));
        var rows = await Dismissals();
        Assert.Equal([(deadlift, 1, 115m)], rows);

        // Both rep counts of the squat are stored, and the page has nothing left: it sends back to the home page.
        await browser.Post($"/prs/attempts?handler=Ignore&id={squat}", await browser.AntiforgeryToken("/prs/attempts"));
        Assert.Equal(3, (await Dismissals()).Count);
        var empty = await browser.Get("/prs/attempts");
        Assert.Equal(HttpStatusCode.Redirect, empty.StatusCode);
        Assert.Equal("/", empty.Headers.Location!.OriginalString);

        // A higher estimate brings the lift back.
        await ForTime(browser, deadlift, "5", "110", Today.AddDays(-1));
        Assert.Equal(["Deadlift"], (await (await browser.Get("/prs/attempts")).ReadHtml()).QuerySelectorAll("[data-attempts=card] .row-title").Select(c => c.TextContent));
    }

    [Fact]
    public async Task Lifts_to_retest_come_after_the_cards_with_Retester_and_alone_they_keep_the_page_and_the_tile_link_says_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        var old = Today.AddDays(-120);
        await Record(browser, deadlift, 1, "140", old);
        for (var i = 1; i <= 3; i++)
        {
            await Force(browser, deadlift, old.AddDays(i * 5));
        }

        // Alone: no card, but the page is not empty.
        var alone = await (await browser.Get("/prs/attempts")).ReadHtml();
        Assert.Empty(alone.QuerySelectorAll("[data-attempts=card]"));
        Assert.Null(alone.QuerySelector("[data-attempts=try]"));

        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));

        var page = await (await browser.Get("/prs/attempts")).ReadHtml();
        var sections = page.QuerySelectorAll("main section[aria-labelledby]").Select(s => s.GetAttribute("aria-labelledby")!);
        Assert.Equal(["h-try", "h-retest"], sections);
        Assert.Equal("À retester", page.QuerySelector("#h-retest")!.TextContent);
        var retest = page.QuerySelector("[data-attempts=retest-card]")!;
        Assert.Equal("Deadlift", retest.QuerySelector(".row-title")!.TextContent);
        Assert.Equal($"/lifts/{deadlift}", retest.QuerySelector(".row-title")!.GetAttribute("href"));
        Assert.Equal("1RM · 140\u00a0kg", retest.QuerySelector(".row-main > .num")!.TextContent);
        Assert.Equal("Il y a 4 mois, travaillé depuis.", retest.QuerySelector(".row-main > .muted")!.TextContent);
        var again = retest.QuerySelector(".pr-try-actions a.btn")!;
        Assert.Equal("Retester", again.TextContent.Trim());
        Assert.Equal($"/prs/session?lift={deadlift}&reps-{deadlift}=1", again.GetAttribute("href"));
        Assert.Null(retest.QuerySelector("button"));

        var more = (await (await browser.Get("/")).ReadHtml()).QuerySelector("li[data-home=prog-force] .prog-foot a.text-link")!;
        Assert.Equal("+ 1 à retester", more.TextContent);
        Assert.Equal("/prs/attempts", more.GetAttribute("href"));
    }

    [Fact]
    public async Task With_nothing_to_attempt_or_retest_the_page_sends_back_to_the_home_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/prs/attempts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Another_athletes_records_are_not_read_and_ignoring_a_lift_of_mine_stores_nothing_for_them()
    {
        var mine = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        var squat = await LiftId("back squat");
        await Record(mine, squat, 1, "100");
        await ForTime(mine, squat, "5", "100", Today.AddDays(-1));
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        Assert.Equal(HttpStatusCode.Redirect, (await other.Get("/prs/attempts")).StatusCode);
        await other.Post($"/prs/attempts?handler=Ignore&id={squat}", await other.AntiforgeryToken("/prs/new"));

        Assert.Empty(await Dismissals());
        Assert.Equal(["Back squat"], (await (await mine.Get("/prs/attempts")).ReadHtml()).QuerySelectorAll("[data-attempts=card] .row-title").Select(c => c.TextContent));
    }

    private async Task<List<(Guid Lift, int Reps, decimal Estimate)>> Dismissals()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().PrAttemptDismissals.IgnoreQueryFilters().AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        return [.. rows.OrderBy(d => d.Reps).Select(d => (d.MovementId, (int)d.Reps, d.EstimateKg))];
    }

    private static async Task<string> ForTime(HttpClient browser, Guid lift, string reps, string load, DateOnly day) =>
        (await Save(browser, ("Date", Iso(day)), ("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", lift.ToString()), ("Parts[0].Reps[0]", reps),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", load),
            ("Parts[0].CapMin", "10"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "0")));

    private static async Task Force(HttpClient browser, Guid lift, DateOnly day) =>
        await Save(browser, ("Date", Iso(day)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "50"));

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, DateOnly? day = null)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", day is { } d ? Iso(d) : "2026-03-01"), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>Saves a session; its address.</summary>
    private static async Task<string> Save(HttpClient browser, params (string, string)[] fields)
    {
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
