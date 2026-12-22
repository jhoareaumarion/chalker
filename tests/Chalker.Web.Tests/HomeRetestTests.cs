using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #614, ADR 0048: the lift to retest at the top of Mes PR.
public class HomeRetestTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-prs]");

    private static AngleSharp.Dom.IElement? Question(AngleSharp.Html.Dom.IHtmlDocument page) => Block(page)?.QuerySelector(".card-link a.stretched");

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, DateOnly date)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", Iso(date)), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>A done Force session of one light set, which makes no record by itself.</summary>
    private static async Task Force(HttpClient browser, Guid lift, DateOnly date, string load = "50", bool warmup = false)
    {
        var fields = new List<(string, string)> { ("Date", Iso(date)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", load) };
        if (warmup)
        {
            fields.Add(("Parts[0].Sets[0].Warmup", "true"));
        }

        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task Trained(HttpClient browser, Guid lift, DateOnly after)
    {
        for (var i = 1; i <= 3; i++)
        {
            await Force(browser, lift, after.AddDays(i * 5));
        }
    }

    private static async Task<Guid> AthleteOf(HttpClient browser) => Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete")));

    /// <summary>A done Renfo planned for the lift (ADR 0046) on a day.</summary>
    private async Task Renfo(Guid athlete, Guid lift, DateOnly day)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var performed = day.ToDateTime(new TimeOnly(18, 0));
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.Accessory, "Renfo")], performed.AddHours(1));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        session.PlanForLifts([lift]);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_PR_of_4_months_trained_since_is_asked_as_one_line_that_opens_the_picker_with_the_lift_and_reps_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var pr = Today.AddDays(-120);
        await Record(browser, squat, 5, "100", pr);
        await Trained(browser, squat, pr);

        var page = await (await browser.Get("/")).ReadHtml();

        var link = Question(page)!;
        Assert.Equal("Ton PR de Back squat (5RM, 100\u00a0kg) date de 4\u00a0mois. Prévoir une séance PR\u202f?", link.TextContent);
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=5", link.GetAttribute("href"));
        Assert.Equal("Mes PR", Block(page)!.QuerySelector("h2")!.TextContent);
        Assert.Empty(Block(page)!.QuerySelectorAll("ul.list"));

        var picker = await (await browser.Get(link.GetAttribute("href")!)).ReadHtml();
        Assert.Equal([squat.ToString()], picker.QuerySelectorAll("input[name=lift]:checked").Select(i => i.GetAttribute("value")));
        Assert.Equal(["5"], picker.QuerySelectorAll($"input[name=reps-{squat}]:checked").Select(i => i.GetAttribute("value")));
    }

    [Fact]
    public async Task The_line_comes_before_the_recent_PRs_when_there_are_some()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var pr = Today.AddDays(-120);
        await Record(browser, squat, 5, "100", pr);
        await Trained(browser, squat, pr);
        await Force(browser, await LiftId("deadlift"), Today.AddDays(-2), "120");

        var block = Block(await (await browser.Get("/")).ReadHtml())!;

        Assert.NotNull(block.QuerySelector(".card-link a.stretched"));
        Assert.Single(block.QuerySelectorAll("ul.list > li"));
        Assert.True(block.QuerySelector("ul.list")!.CompareDocumentPosition(block.QuerySelector(".card-link")!).HasFlag(AngleSharp.Dom.DocumentPositions.Preceding));
    }

    [Fact]
    public async Task A_PR_of_less_than_12_weeks_or_not_trained_enough_since_gives_no_line_and_no_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Record(browser, squat, 5, "100", Today.AddDays(-83));
        await Trained(browser, squat, Today.AddDays(-83));
        await Record(browser, deadlift, 5, "120", Today.AddDays(-150));
        await Force(browser, deadlift, Today.AddDays(-100));
        await Force(browser, deadlift, Today.AddDays(-90));
        await Force(browser, deadlift, Today.AddDays(-80), warmup: true);

        Assert.Null(Block(await (await browser.Get("/")).ReadHtml()));
    }

    [Fact]
    public async Task A_done_Renfo_planned_for_the_lift_is_enough()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 3, "100", Today.AddDays(-100));
        await Renfo(await AthleteOf(browser), squat, Today.AddDays(-10));

        Assert.Equal("/prs/session?lift=" + squat + "&reps-" + squat + "=3", Question(await (await browser.Get("/")).ReadHtml())!.GetAttribute("href"));
    }

    [Fact]
    public async Task One_candidate_is_shown_the_lift_trained_most_recently_then_the_oldest_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var athlete = await AthleteOf(browser);
        await Record(browser, squat, 5, "100", Today.AddDays(-200));
        await Record(browser, deadlift, 1, "150", Today.AddDays(-100));
        await Renfo(athlete, squat, Today.AddDays(-30));
        await Renfo(athlete, deadlift, Today.AddDays(-5));

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Contains("Deadlift", Question(page)!.TextContent, StringComparison.Ordinal);
        Assert.Single(Block(page)!.QuerySelectorAll(".card-link"));
    }

    [Fact]
    public async Task A_drop_lift_is_offered_at_1_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var hang = await LiftId("hang power snatch");
        var athlete = await AthleteOf(browser);
        await Record(browser, hang, 3, "60", Today.AddDays(-100));
        await Renfo(athlete, hang, Today.AddDays(-5));

        Assert.Null(Block(await (await browser.Get("/")).ReadHtml()));

        await Record(browser, hang, 1, "70", Today.AddDays(-100));

        Assert.Contains("(1RM, 70", Question(await (await browser.Get("/")).ReadHtml())!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plan_for_today_hides_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 5, "100", Today.AddDays(-120));
        await Renfo(await AthleteOf(browser), squat, Today.AddDays(-10));
        Assert.NotNull(Question(await (await browser.Get("/")).ReadHtml()));

        var saved = await browser.Post("/sessions/plan?skill=knee-push-up", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today) + "T23:00"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        Assert.Null(Question(await (await browser.Get("/")).ReadHtml()));
    }

    [Fact]
    public async Task A_session_done_today_does_not_hide_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 5, "100", Today.AddDays(-120));
        await Renfo(await AthleteOf(browser), squat, Today.AddDays(-10));
        await Force(browser, await LiftId("deadlift"), Today);

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.NotNull(Question(page));
        Assert.NotNull(page.QuerySelector("main section[aria-labelledby=h-todo] article.todo-card"));
    }

    [Fact]
    public async Task A_PR_offer_waiting_hides_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Record(browser, squat, 5, "100", Today.AddDays(-120));
        await Renfo(await AthleteOf(browser), squat, Today.AddDays(-10));
        await Force(browser, deadlift, Today.AddDays(-20), "140");
        Assert.NotNull(Question(await (await browser.Get("/")).ReadHtml()));

        // The record the session made goes: its set is now an offer.
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync("DELETE FROM rep_max_records WHERE reps = 5 AND load_kg = 140", TestContext.Current.CancellationToken);
        }

        var page = await (await browser.Get("/")).ReadHtml();
        Assert.NotNull(page.QuerySelector("a[href='/records/offers']"));
        Assert.Null(Question(page));
    }
}
