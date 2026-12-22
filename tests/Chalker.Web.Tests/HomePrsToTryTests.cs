using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #875, ADR 0060: the block « PR à tenter » of the home page, « Prévoir », « Ignorer », and the line after a save.
public class HomePrsToTryTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("section[data-home=pr-try]");

    [Fact]
    public async Task The_block_is_between_Regularite_and_Mes_PR_with_a_line_per_lift_its_rep_counts_its_source_and_two_buttons()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "105");
        await Record(browser, squat, 3, "95");
        await Record(browser, squat, 5, "87.5");
        var day = Today.AddDays(-2);
        await ForTime(browser, squat, "5", "95", day);
        // A recent PR, so that Mes PR shows too.
        var bench = await LiftId("bench press");
        await Record(browser, bench, 1, "60");
        await Record(browser, bench, 1, "65", Today.AddDays(-1));

        var page = await (await browser.Get("/")).ReadHtml();

        var block = Block(page)!;
        Assert.Equal(["h-regularity", "h-try", "h-prs"], page.QuerySelectorAll("main section[aria-labelledby]").Select(s => s.GetAttribute("aria-labelledby")!).Where(h => h is "h-regularity" or "h-try" or "h-prs"));
        Assert.Equal("PR à tenter", block.QuerySelector("h2")!.TextContent.Trim());
        var line = Assert.Single(block.QuerySelectorAll("li.pr-try-line"));
        var name = line.QuerySelector("a.row-title")!;
        Assert.Equal("Back squat", name.TextContent);
        Assert.Equal($"/lifts/{squat}", name.GetAttribute("href"));
        Assert.NotNull(line.QuerySelector("svg.lift-picto"));
        var rows = line.QuerySelectorAll(".pr-try-counts > div").Select(r => (r.QuerySelector("dt")!.TextContent, Flat(r.QuerySelector("dd")!.TextContent))).ToList();
        Assert.Equal([("1RM", "PR actuel 105 kg →, possible ≈estimé 110 kg"), ("3RM", "PR actuel 95 kg →, possible ≈estimé 100 kg"), ("5RM", "PR actuel 87,5 kg →, possible ≈estimé 95 kg")], rows);
        Assert.Equal($"D’après 5 × 95 kg, For Time du {day.ToString("d MMM", French)}.", line.QuerySelector(".row-main > span.small")!.TextContent);
        var buttons = line.QuerySelectorAll(".pr-try-actions > *").ToList();
        Assert.Equal(["Prévoir", "Ignorer"], buttons.Select(b => b.TextContent.Trim()));
        Assert.DoesNotContain("btn-primary", string.Concat(buttons.Select(b => b.OuterHtml.Split('>')[0])), StringComparison.Ordinal);
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=1", buttons[0].GetAttribute("href"));
        Assert.Equal("Prévoir une séance PR de Back squat", buttons[0].GetAttribute("aria-label"));
        Assert.Null(block.QuerySelector("a.text-link"));
    }

    [Fact]
    public async Task Without_a_PR_to_attempt_there_is_no_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "130");
        await ForTime(browser, squat, "5", "95", Today.AddDays(-1));

        Assert.Null(Block(await (await browser.Get("/")).ReadHtml()));
    }

    [Fact]
    public async Task Three_lifts_at_most_newest_set_first_then_Voir_les_N_to_the_board()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var lifts = new[] { "back squat", "deadlift", "front squat", "bench press" };
        for (var i = 0; i < lifts.Length; i++)
        {
            var lift = await LiftId(lifts[i]);
            await Record(browser, lift, 1, "100");
            await ForTime(browser, lift, "5", "100", Today.AddDays(-10 + i));
        }

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.Equal(["Bench press", "Front squat", "Deadlift"], block.QuerySelectorAll("li.pr-try-line a.row-title").Select(a => a.TextContent));
        var more = block.QuerySelector("a.text-link")!;
        Assert.Equal("Voir les 4", more.TextContent.Trim());
        Assert.Equal("/prs", more.GetAttribute("href"));
    }

    [Fact]
    public async Task A_plan_of_today_or_later_with_a_Force_part_of_the_lift_at_a_rep_count_says_so_and_opens_the_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        foreach (var lift in new[] { squat, deadlift })
        {
            await Record(browser, lift, 1, "100");
            await ForTime(browser, lift, "5", "100", Today.AddDays(-1));
        }

        // A plan holding the squat at 5 reps, which is not a rep count to attempt, and the deadlift at 1 rep.
        var at = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).AddDays(2).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var squatPlan = await Plan(browser, at, squat, "5", "60");
        var deadliftPlan = await Plan(browser, at, deadlift, "1", "110");

        var page = await (await browser.Get("/")).ReadHtml();

        var lines = Block(page)!.QuerySelectorAll("li.pr-try-line").ToList();
        var squatLine = lines.Single(l => l.QuerySelector("a.row-title")!.TextContent == "Back squat");
        Assert.Equal("Prévoir", squatLine.QuerySelector(".pr-try-actions a")!.TextContent.Trim());
        var deadliftLine = lines.Single(l => l.QuerySelector("a.row-title")!.TextContent == "Deadlift");
        var planned = deadliftLine.QuerySelector(".pr-try-actions a")!;
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).AddDays(2).DateTime);
        Assert.Equal($"Prévu le {date.ToString("ddd d MMM", French)}", planned.TextContent.Trim());
        Assert.Equal(deadliftPlan, planned.GetAttribute("href"));
        Assert.NotEqual(squatPlan, planned.GetAttribute("href"));
    }

    [Fact]
    public async Task Ignorer_hides_the_whole_lift_with_one_row_per_rep_count_through_a_form_post_back_to_the_home_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        foreach (var lift in new[] { squat, deadlift })
        {
            await Record(browser, lift, 1, "100");
            await Record(browser, lift, 3, "90");
            await ForTime(browser, lift, "5", "100", Today.AddDays(-1));
        }

        var page = await (await browser.Get("/")).ReadHtml();
        var form = page.QuerySelectorAll("li.pr-try-line").Single(l => l.QuerySelector("a.row-title")!.TextContent == "Back squat").QuerySelector("form")!;
        Assert.Equal("post", form.GetAttribute("method"), ignoreCase: true);
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Ignorer les PR à tenter de Back squat", form.QuerySelector("button")!.GetAttribute("aria-label"));
        var ignored = await browser.Post(form.GetAttribute("action")!, await browser.AntiforgeryToken("/"));

        Assert.Equal(HttpStatusCode.Redirect, ignored.StatusCode);
        Assert.Equal("/", ignored.Headers.Location!.OriginalString);
        Assert.Equal([$"{squat}|1|115.00", $"{squat}|3|105.00"], await Dismissals());
        var after = await (await browser.Get("/")).ReadHtml();
        Assert.Equal(["Deadlift"], Block(after)!.QuerySelectorAll("li.pr-try-line a.row-title").Select(a => a.TextContent));
        // The lift page hides the same rep counts, and a higher estimate brings the lift back.
        Assert.Null((await (await browser.Get($"/lifts/{squat}")).ReadHtml()).QuerySelector(".pr-try"));
        await ForTime(browser, squat, "5", "105", Today);
        Assert.Contains("Back squat", (await (await browser.Get("/")).ReadHtml()).QuerySelectorAll("li.pr-try-line a.row-title").Select(a => a.TextContent));
    }

    [Fact]
    public async Task Ignorer_needs_the_antiforgery_token_and_a_lift_with_nothing_to_attempt_stores_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100");
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));

        var noToken = await browser.Post($"/?handler=IgnoreTry&id={squat}", null);
        Assert.Equal(HttpStatusCode.Forbidden, noToken.StatusCode);
        var other = await browser.Post($"/?handler=IgnoreTry&id={await LiftId("deadlift")}", await browser.AntiforgeryToken("/"));
        Assert.Equal(HttpStatusCode.Redirect, other.StatusCode);
        Assert.Empty(await Dismissals());
    }

    [Fact]
    public async Task While_the_block_shows_the_retest_question_does_not_and_it_comes_back_without_the_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var old = Today.AddDays(-120);
        await Record(browser, squat, 5, "100", old);
        for (var i = 1; i <= 3; i++)
        {
            await Force(browser, squat, old.AddDays(i * 5));
        }

        var asked = await (await browser.Get("/")).ReadHtml();
        Assert.Null(Block(asked));
        Assert.NotNull(asked.QuerySelector("main section[aria-labelledby=h-prs] .card-link a.stretched"));

        await Record(browser, squat, 1, "100", old);
        await ForTime(browser, squat, "5", "100", Today.AddDays(-1));
        var shown = await (await browser.Get("/")).ReadHtml();

        Assert.NotNull(Block(shown));
        Assert.Null(shown.QuerySelector("main section[aria-labelledby=h-prs]"));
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

    private static string Flat(string text) => string.Join(' ', text.Replace("\u00a0", " ", StringComparison.Ordinal).Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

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

    /// <summary>The ignored PRs of every athlete as "lift|reps|estimate".</summary>
    private async Task<List<string>> Dismissals()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQuery<string>($"SELECT concat(movement_id, '|', reps, '|', estimate_kg) AS \"Value\" FROM pr_attempt_dismissals ORDER BY reps, estimate_kg").ToListAsync(TestContext.Current.CancellationToken);
    }
}
