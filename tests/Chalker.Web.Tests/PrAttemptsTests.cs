using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #874, ADR 0060 rule 2: the PR a recent set lets the athlete expect, beside the PR on the board and on the lift page.
public class PrAttemptsTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task The_board_shows_the_estimate_under_the_PR_without_kg_and_the_set_it_comes_from_under_the_cells()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 1, "110");
        await Record(browser, deadlift, 3, "100");
        var day = Today.AddDays(-1);
        await ForTime(browser, deadlift, "12", "100", day);

        var row = (await (await browser.Get("/prs")).ReadHtml()).QuerySelector("li.lift-row")!;

        var cells = row.QuerySelectorAll(".pr-cell").ToList();
        Assert.Equal(["≈estimé 115 kg", "≈estimé 105 kg", ""], cells.Select(c => c.QuerySelector(".pr-cell-try")?.TextContent.Trim() ?? ""));
        var tag = cells[0].QuerySelector(".pr-cell-try .tag")!;
        Assert.Equal("≈", tag.QuerySelector("[aria-hidden=true]")!.TextContent);
        Assert.Equal("115", string.Concat(tag.ChildNodes.OfType<AngleSharp.Dom.IText>().Select(t => t.Data)));
        Assert.Equal($"≈ D’après 5 × 100 kg, For Time du {day.ToString("d MMM", French)}", row.QuerySelector(".pr-try-source")!.TextContent);
        Assert.Single(row.QuerySelectorAll("a"));
    }

    [Fact]
    public async Task A_rep_count_without_a_record_a_PR_not_reached_and_a_set_of_the_plan_show_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "130");
        await ForTime(browser, squat, "5", "100", Today);

        var board = await (await browser.Get("/prs")).ReadHtml();

        Assert.Null(board.QuerySelector(".pr-try-source"));
        Assert.Empty(board.QuerySelectorAll(".pr-cell-try"));
        Assert.Null((await (await browser.Get($"/lifts/{squat}")).ReadHtml()).QuerySelector(".pr-try"));
    }

    [Fact]
    public async Task The_lift_page_shows_the_card_of_a_rep_count_with_its_session_and_the_two_buttons()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 1, "110");
        var day = Today.AddDays(-2);
        var session = await ForTime(browser, deadlift, "12", "100", day);

        var page = await (await browser.Get($"/lifts/{deadlift}")).ReadHtml();

        var card = page.QuerySelector("section.pr-try")!;
        Assert.Equal("PR à tenter", card.QuerySelector("h2")!.TextContent.Trim());
        Assert.Equal("≈estimé 115 kg possible en 1RM", card.QuerySelector("p.num")!.TextContent.Trim().Replace("\u00a0", " ", StringComparison.Ordinal).Replace("  ", " ", StringComparison.Ordinal));
        var text = card.QuerySelector("p.small")!.TextContent;
        Assert.StartsWith($"D’après 5 × 100 kg au For Time du {day.ToString("d MMM", French)}, compté comme 5 répétitions au plus", text, StringComparison.Ordinal);
        Assert.EndsWith("Une estimation\u202f; seule une tentative en fait un record.", text, StringComparison.Ordinal);
        var link = card.QuerySelector("p.small a")!.GetAttribute("href")!;
        Assert.StartsWith("/sessions", link, StringComparison.Ordinal);
        Assert.Contains("#session-", link, StringComparison.Ordinal);
        Assert.EndsWith(session.Split('/')[^1], link, StringComparison.Ordinal);
        Assert.Equal($"/prs/session?lift={deadlift}&reps-{deadlift}=1", card.QuerySelector("a.btn")!.GetAttribute("href"));
        Assert.Equal("Prévoir une séance PR", card.QuerySelector("a.btn")!.TextContent.Trim());
        var form = card.QuerySelector("form[method=post]")!;
        Assert.Contains("handler=Ignore", form.GetAttribute("action"), StringComparison.Ordinal);
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Ignorer", form.QuerySelector("button[type=submit]")!.TextContent);
        // The tab of another rep count has no PR to attempt.
        Assert.Null((await (await browser.Get($"/lifts/{deadlift}?reps=3")).ReadHtml()).QuerySelector(".pr-try"));
    }

    [Fact]
    public async Task A_Renfo_set_feeds_the_estimate_and_the_card_does_not_say_a_WOD_counts_5_reps_at_most()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await Save(browser, ("Date", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", squat.ToString()), ("Parts[0].Reps[0]", "8"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "90"));

        var card = (await (await browser.Get($"/lifts/{squat}")).ReadHtml()).QuerySelector("section.pr-try")!;

        // 8 x 90 kg: e1RM 114 kg, 112.5 rounded down.
        Assert.Contains("112,5", card.TextContent, StringComparison.Ordinal);
        Assert.Contains("D’après 8 × 90 kg au Renfo du", card.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("5 répétitions au plus", card.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ignoring_stores_the_estimate_hides_the_rep_count_everywhere_until_a_higher_estimate_and_works_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 1, "110");
        await Record(browser, deadlift, 3, "100");
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-3));

        var page = await (await browser.Get($"/lifts/{deadlift}")).ReadHtml();
        var action = page.QuerySelector("section.pr-try form")!.GetAttribute("action")!;
        var ignored = await browser.Post(action, await browser.AntiforgeryToken($"/lifts/{deadlift}"));

        Assert.Equal(HttpStatusCode.Redirect, ignored.StatusCode);
        Assert.Equal($"/lifts/{deadlift}?reps=1", ignored.Headers.Location!.OriginalString);
        Assert.Equal(["1|115.00"], await Dismissals());
        Assert.Null((await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));
        // The 3RM stays on the board; the 1RM does not.
        var cells = (await (await browser.Get("/prs")).ReadHtml()).QuerySelectorAll("li.lift-row .pr-cell").ToList();
        Assert.Equal([false, true, false], cells.Select(c => c.QuerySelector(".pr-cell-try") is not null));

        // A set with the same estimate does not bring it back; a higher one does.
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-2));
        Assert.Null((await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));
        await ForTime(browser, deadlift, "5", "105", Today.AddDays(-1));
        var back = (await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try")!;
        Assert.Contains("122,5", back.QuerySelector(".tag")!.TextContent, StringComparison.Ordinal);

        // Ignoring again replaces the estimate: one row.
        await browser.Post(back.QuerySelector("form")!.GetAttribute("action")!, await browser.AntiforgeryToken($"/lifts/{deadlift}"));
        Assert.Equal(["1|122.50"], await Dismissals());
    }

    [Fact]
    public async Task Ignoring_needs_the_antiforgery_token_nothing_happens_for_a_rep_count_without_a_PR_to_attempt_and_another_athlete_is_not_touched()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Autre"));
        var deadlift = await LiftId("deadlift");
        foreach (var athlete in new[] { browser, other })
        {
            await Record(athlete, deadlift, 1, "110");
            await ForTime(athlete, deadlift, "5", "100", Today.AddDays(-1));
        }

        var noToken = await browser.Post($"/lifts/{deadlift}?handler=Ignore&reps=1", null);
        Assert.Equal(HttpStatusCode.Forbidden, noToken.StatusCode);
        var none = await browser.Post($"/lifts/{deadlift}?handler=Ignore&reps=5", await browser.AntiforgeryToken($"/lifts/{deadlift}"));
        Assert.Equal(HttpStatusCode.Redirect, none.StatusCode);
        Assert.Empty(await Dismissals());

        await browser.Post($"/lifts/{deadlift}?handler=Ignore&reps=1", await browser.AntiforgeryToken($"/lifts/{deadlift}"));

        Assert.Equal(["1|115.00"], await Dismissals());
        Assert.NotNull((await (await other.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));
    }

    [Fact]
    public async Task A_set_older_than_12_weeks_and_a_record_that_reaches_the_estimate_remove_the_PR_to_attempt()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 1, "110");
        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-85));
        Assert.Null((await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));

        await ForTime(browser, deadlift, "5", "100", Today.AddDays(-84));
        Assert.NotNull((await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));

        await Record(browser, deadlift, 1, "115");
        Assert.Null((await (await browser.Get($"/lifts/{deadlift}")).ReadHtml()).QuerySelector(".pr-try"));
    }

    private static async Task<string> ForTime(HttpClient browser, Guid lift, string reps, string load, DateOnly day) =>
        (await Save(browser, ("Date", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", lift.ToString()), ("Parts[0].Reps[0]", reps),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", load),
            ("Parts[0].CapMin", "10"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "0"))).Headers.Location!.OriginalString;

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", "2026-03-01"), ("Note", ""));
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

    /// <summary>The ignored PRs of every athlete as "reps|estimate".</summary>
    private async Task<List<string>> Dismissals()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQuery<string>($"SELECT concat(reps, '|', estimate_kg) AS \"Value\" FROM pr_attempt_dismissals ORDER BY reps, estimate_kg").ToListAsync(TestContext.Current.CancellationToken);
    }
}
