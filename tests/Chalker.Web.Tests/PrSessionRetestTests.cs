using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #623, ADR 0048: the lifts worth retesting stand out in the PR session picker.
public class PrSessionRetestTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement Tile(AngleSharp.Html.Dom.IHtmlDocument page, Guid lift) => page.QuerySelector($"main input[name=lift][value='{lift}']")!.ParentElement!;

    private static AngleSharp.Dom.IElement? Mark(AngleSharp.Html.Dom.IHtmlDocument page, Guid lift) => Tile(page, lift).QuerySelector("[data-retest]");

    private static IEnumerable<string?> Checked(AngleSharp.Html.Dom.IHtmlDocument page, Guid lift) => page.QuerySelectorAll($"input[name=reps-{lift}]:checked").Select(i => i.GetAttribute("value"));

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
    public async Task A_lift_to_retest_is_marked_with_its_rep_count_and_the_age_of_the_PR_and_says_it_in_words()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var pr = Today.AddDays(-100);
        await Record(browser, squat, 5, "100", pr);
        await Trained(browser, squat, pr);

        var mark = Mark(await (await browser.Get("/prs/session")).ReadHtml(), squat)!;

        Assert.Equal("5RM · 3 mois", mark.QuerySelector("[aria-hidden=true]:not(svg)")!.TextContent);
        Assert.Equal("À retester\u00a0: 5RM, PR de 3 mois.", mark.QuerySelector(".visually-hidden")!.TextContent.Trim());
        Assert.Contains("#i-target", mark.QuerySelector("use")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Contains("ton PR de 5RM date de 3 mois", (await (await browser.Get("/prs/session")).ReadHtml()).QuerySelector($"[data-chosen='{squat}'] .hint")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ticking_a_marked_lift_chooses_its_lowest_rep_count_unless_the_address_says_otherwise()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var press = await LiftId("strict press");
        var squat = await LiftId("back squat");
        var pr = Today.AddDays(-120);
        await Record(browser, press, 3, "40", pr);
        await Record(browser, press, 1, "45", pr);
        await Record(browser, squat, 5, "100", pr);
        await Trained(browser, press, pr);
        await Trained(browser, squat, pr);

        var page = await (await browser.Get("/prs/session")).ReadHtml();

        Assert.Equal(["1"], Checked(page, press));
        Assert.Equal(["5"], Checked(page, squat));
        Assert.Equal("1RM, 3RM · 4 mois", Mark(page, press)!.QuerySelector("[aria-hidden=true]:not(svg)")!.TextContent);
        Assert.Equal("À retester\u00a0: 1RM, 3RM, PR de 4 mois.", Mark(page, press)!.QuerySelector(".visually-hidden")!.TextContent.Trim());
        Assert.Contains("1RM (4 mois), 3RM (4 mois)", page.QuerySelector($"[data-chosen='{press}'] .hint")!.TextContent, StringComparison.Ordinal);

        var asked = await (await browser.Get($"/prs/session?lift={press}&reps-{press}=3")).ReadHtml();
        Assert.Equal(["3"], Checked(asked, press));
    }

    [Fact]
    public async Task Every_candidate_is_marked_whatever_is_planned_or_offered()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var athlete = await AthleteOf(browser);
        await Record(browser, squat, 5, "100", Today.AddDays(-200));
        await Record(browser, deadlift, 1, "150", Today.AddDays(-100));
        await Renfo(athlete, squat, Today.AddDays(-30));
        await Renfo(athlete, deadlift, Today.AddDays(-5));
        await Force(browser, await LiftId("front squat"), Today.AddDays(-20), "140");
        var saved = await browser.Post("/sessions/plan?skill=knee-push-up", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today) + "T23:00"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        // The record the session made goes: its set is now an offer.
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync("DELETE FROM rep_max_records WHERE reps = 5 AND load_kg = 140", TestContext.Current.CancellationToken);
        }

        var page = await (await browser.Get("/prs/session")).ReadHtml();

        Assert.NotNull(Mark(page, squat));
        Assert.NotNull(Mark(page, deadlift));
        Assert.Equal(2, page.QuerySelectorAll("main [data-retest]").Length);
        Assert.NotNull((await (await browser.Get("/")).ReadHtml()).QuerySelector("a[href='/records/offers']"));
    }

    [Fact]
    public async Task Lifts_without_a_record_with_a_recent_PR_or_not_trained_since_look_as_today()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var press = await LiftId("strict press");
        await Record(browser, squat, 5, "100", Today.AddDays(-83));
        await Trained(browser, squat, Today.AddDays(-83));
        await Record(browser, deadlift, 5, "120", Today.AddDays(-150));
        await Force(browser, deadlift, Today.AddDays(-100));
        await Force(browser, deadlift, Today.AddDays(-90));
        await Force(browser, deadlift, Today.AddDays(-80), warmup: true);
        await Force(browser, press, Today.AddDays(-10));

        var page = await (await browser.Get("/prs/session")).ReadHtml();

        Assert.Empty(page.QuerySelectorAll("main [data-retest]"));
        Assert.DoesNotContain(page.QuerySelectorAll("main .hint"), h => h.TextContent.Contains("À retester", StringComparison.Ordinal));
        Assert.Equal(["1"], Checked(page, squat));
        Assert.Equal(["1"], Checked(page, press));
    }

    [Fact]
    public async Task Marked_lifts_keep_their_place_in_their_family()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var front = await LiftId("front squat");
        var before = (await (await browser.Get("/prs/session")).ReadHtml()).QuerySelectorAll("main input[name=lift]").Select(i => i.GetAttribute("value")).ToList();
        await Record(browser, front, 3, "80", Today.AddDays(-100));
        await Renfo(await AthleteOf(browser), front, Today.AddDays(-5));

        var page = await (await browser.Get("/prs/session")).ReadHtml();

        Assert.NotNull(Mark(page, front));
        Assert.Equal(before, page.QuerySelectorAll("main input[name=lift]").Select(i => i.GetAttribute("value")));
    }
}
