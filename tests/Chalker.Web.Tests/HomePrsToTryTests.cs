using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1006, ADR 0064 section 4: the tile « Force » of « Progression »; #875, ADR 0060: the line after a save.
public class HomePrsToTryTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement Tile(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("section[data-home=progression] li[data-home=prog-force]")!;

    private static string Text(AngleSharp.Dom.IElement tile, string selector) => tile.QuerySelector(selector)!.TextContent.Trim();

    [Fact]
    public async Task Force_shows_the_PR_to_attempt_with_the_largest_expected_gain_its_pictogram_the_others_and_Prevoir()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "105");
        await Record(browser, squat, 3, "95");
        await Record(browser, squat, 5, "87.5");
        // 5 × 95 kg: 1RM ≈ 110 (+5 %), 3RM ≈ 100 (+5 %), 5RM ≈ 95 (+9 %).
        await ForTime(browser, squat, "5", "95", Today.AddDays(-2));

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal(["h-todo", "h-forme", "h-prog"], page.QuerySelectorAll("main section[aria-labelledby]").Select(s => s.GetAttribute("aria-labelledby")!));
        Assert.Equal("Progression", page.QuerySelector("#h-prog")!.TextContent);
        var tile = Tile(page);
        var link = tile.QuerySelector("h3 a.stretched")!;
        Assert.Equal("Force", link.TextContent);
        Assert.Equal($"/lifts/{squat}", link.GetAttribute("href"));
        Assert.Equal("Force : Back squat, 5RM de 87,5 kg, ≈ 95 kg possible, +9\u202f%. Voir le lift", link.GetAttribute("aria-label"));
        Assert.NotNull(tile.QuerySelector("h3 svg.kpi-chev"));
        Assert.NotNull(tile.QuerySelector(".prog-force-body svg.lift-picto"));
        Assert.Equal("Back squat · 5RM", Text(tile, ".prog-force-main .kpi-sub"));
        Assert.Equal("87,5 → ≈ 95\u202fkg +9\u202f%", Text(tile, ".kpi-value"));
        Assert.Equal("+9\u202f%", Text(tile, ".prog-gain"));
        var more = tile.QuerySelector(".prog-foot a.text-link")!;
        Assert.Equal("+ 2 autres PR à tenter", more.TextContent);
        // #1013 builds the page « PR à tenter »; until then the PR board.
        Assert.Equal("/prs", more.GetAttribute("href"));
        var plan = tile.QuerySelector(".prog-foot a.prog-action")!;
        Assert.Equal("Prévoir", plan.TextContent.Trim());
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=5", plan.GetAttribute("href"));
        Assert.Equal("Prévoir une séance PR de Back squat", plan.GetAttribute("aria-label"));
        Assert.DoesNotContain("btn-primary", plan.ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_lift_with_the_largest_gain_comes_first_whatever_its_date_and_one_other_PR_is_said_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Record(browser, squat, 1, "100");
        await Record(browser, deadlift, 1, "80");
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-10));
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));

        var tile = Tile(await (await browser.Get("/")).ReadHtml());

        Assert.Equal("Deadlift · 1RM", Text(tile, ".prog-force-main .kpi-sub"));
        Assert.Equal("+44\u202f%", Text(tile, ".prog-gain"));
        Assert.Equal("+ 1 autre PR à tenter", Text(tile, ".prog-foot a.text-link"));
    }

    [Fact]
    public async Task With_the_tiles_PR_alone_there_is_no_link_and_with_a_lift_to_retest_besides_it_says_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));
        Assert.Null(Tile(await (await browser.Get("/")).ReadHtml()).QuerySelector(".prog-foot a.text-link"));

        // A deadlift PR of 4 months, trained since: a lift to retest, on the page « PR à tenter » too.
        var deadlift = await LiftId("deadlift");
        var old = Today.AddDays(-120);
        await Record(browser, deadlift, 5, "120", old);
        for (var i = 1; i <= 3; i++)
        {
            await Force(browser, deadlift, old.AddDays(i * 5));
        }

        var tile = Tile(await (await browser.Get("/")).ReadHtml());
        Assert.Equal("Back squat · 1RM", Text(tile, ".prog-force-main .kpi-sub"));
        Assert.Equal("+ 1 à retester", Text(tile, ".prog-foot a.text-link"));
    }

    [Fact]
    public async Task A_plan_of_today_or_later_with_a_Force_part_of_the_lift_at_a_rep_count_to_attempt_says_Prevu_and_opens_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));

        // 5 reps is not a rep count to attempt; 1 rep is.
        var later = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).AddDays(2);
        var at = later.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        await Plan(browser, at, squat, "5", "60");
        Assert.Equal("Prévoir", Text(Tile(await (await browser.Get("/")).ReadHtml()), "a.prog-action"));
        var plan = await Plan(browser, at, squat, "1", "110");

        var tile = Tile(await (await browser.Get("/")).ReadHtml());

        var planned = tile.QuerySelector("a.prog-action")!;
        var date = DateOnly.FromDateTime(later.DateTime);
        Assert.Equal($"Prévu {date.ToString("ddd d", French)}", planned.TextContent.Trim());
        Assert.Equal(plan, planned.GetAttribute("href"));
        Assert.Contains($", prévu {date.ToString("dddd d MMMM", French)}. Voir le lift", tile.QuerySelector("h3 a")!.GetAttribute("aria-label"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_PR_to_attempt_or_a_lift_to_retest_Force_shows_the_latest_PR_and_with_no_record_how_to_record_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var none = Tile(await (await browser.Get("/")).ReadHtml());
        Assert.Equal("Aucun PR pour l’instant", Text(none, ".kpi-sub"));
        Assert.Equal("—", Text(none, ".kpi-value"));
        Assert.Equal("/prs", none.QuerySelector("h3 a")!.GetAttribute("href"));
        var record = none.QuerySelector("a.prog-action")!;
        Assert.Equal("Enregistrer un max", record.TextContent.Trim());
        Assert.Equal("/prs/new", record.GetAttribute("href"));

        var squat = await LiftId("back squat");
        var press = await LiftId("strict press");
        await Record(browser, squat, 1, "130", Today.AddDays(-30));
        await Record(browser, press, 3, "52.5", Today.AddDays(-10));
        await ForTime(browser, squat, "5", "95", Today.AddDays(-1));

        var latest = Tile(await (await browser.Get("/")).ReadHtml());

        Assert.Equal("Dernier PR · Strict press · 3RM", Text(latest, ".kpi-sub"));
        Assert.Equal("52,5\u202fkg", Text(latest, ".kpi-value"));
        Assert.Equal($"/lifts/{press}", latest.QuerySelector("h3 a")!.GetAttribute("href"));
        Assert.Null(latest.QuerySelector(".prog-foot"));
    }

    [Fact]
    public async Task Another_athletes_records_and_sessions_are_not_read()
    {
        var mine = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        var squat = await LiftId("back squat");
        await Record(mine, squat, 1, "100");
        await ForTime(mine, squat, "5", "100", Today.AddDays(-1));

        var other = Tile(await (await (await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"))).Get("/")).ReadHtml());

        Assert.Equal("Aucun PR pour l’instant", Text(other, ".kpi-sub"));
    }

    [Fact]
    public async Task After_the_save_a_WOD_set_that_raised_a_PR_to_attempt_adds_a_line_per_lift_that_opens_the_home_page_once()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "105");
        await Record(browser, squat, 3, "95");

        var saved = await ForTime(browser, squat, "5", "95", Today);
        var page = await (await browser.Get(saved)).ReadHtml();

        var line = Assert.Single(page.QuerySelectorAll("a.pr-try-saved"));
        Assert.Equal("/", line.GetAttribute("href"));
        Assert.Equal("Nouveau PR à tenter\u202f: Back squat", line.QuerySelector(".row-title")!.TextContent);
        Assert.Equal(["1RM", "3RM"], line.QuerySelectorAll("dt").Select(d => d.TextContent));
        Assert.Equal($"D’après 5 × 95 kg du For Time. Un WOD ne fait pas de record\u202f: ses séries ont pu être coupées.", line.QuerySelector(".row-main > span.small")!.TextContent);
        Assert.Empty((await (await browser.Get(saved)).ReadHtml()).QuerySelectorAll("a.pr-try-saved"));
    }

    [Fact]
    public async Task After_the_save_nothing_is_added_without_a_raised_estimate_for_a_Force_session_or_a_save_that_waited_in_the_outbox()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "130");

        // The estimate does not reach the PR.
        Assert.Empty((await (await browser.Get(await ForTime(browser, squat, "5", "95", Today))).ReadHtml()).QuerySelectorAll("a.pr-try-saved"));

        // A Force session never makes an estimate by itself here: it is a WOD set that is announced.
        await Record(browser, squat, 1, "100", Today.AddDays(-30));
        var force = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", Iso(Today)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "120"));
        Assert.Empty((await (await browser.Get(force.Headers.Location!.OriginalString)).ReadHtml()).QuerySelectorAll("a.pr-try-saved"));

        // Sent from the outbox: the athlete is not on the page, the line is left out.
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 1, "100");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/sessions/new", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", await browser.AntiforgeryToken("/sessions/new")), new("Date", Iso(Today)), new("Parts[0].Type", "for_time"), new("Parts[0].Movements[0]", deadlift.ToString()), new("Parts[0].Reps[0]", "5"),
                new("Parts[0].Qty[0].Line", "0"), new("Parts[0].Qty[0].Unit", "kg"), new("Parts[0].Qty[0].Value", "100"), new("Parts[0].CapMin", "10"), new("Parts[0].Outcome", "finished"), new("Parts[0].TimeMin", "8"), new("Parts[0].TimeSec", "0"),
            ]),
        };
        request.Headers.Add("Chalker-Queued", "1");
        var queued = await browser.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, queued.StatusCode);
        Assert.Empty((await (await browser.Get(queued.Headers.Location!.OriginalString)).ReadHtml()).QuerySelectorAll("a.pr-try-saved"));
    }

    private static async Task<string> ForTime(HttpClient browser, Guid lift, string reps, string load, DateOnly day) =>
        (await Save(browser, ("Date", Iso(day)), ("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", lift.ToString()), ("Parts[0].Reps[0]", reps),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", load),
            ("Parts[0].CapMin", "10"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "0"))).Headers.Location!.OriginalString;

    /// <summary>A Force plan of one set of the lift, on a later day; its address.</summary>
    private static async Task<string> Plan(HttpClient browser, string at, Guid lift, string reps, string load) =>
        (await Save(browser, ("Date", at), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift.ToString()), ("Parts[0].Sets[0].Reps", reps), ("Parts[0].Sets[0].Load", load))).Headers.Location!.OriginalString;

    private static async Task Force(HttpClient browser, Guid lift, DateOnly day) =>
        await Save(browser, ("Date", Iso(day)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "50"));

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, DateOnly? day = null)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", day is { } d ? Iso(d) : "2026-03-01"), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> Save(HttpClient browser, params (string, string)[] fields)
    {
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
