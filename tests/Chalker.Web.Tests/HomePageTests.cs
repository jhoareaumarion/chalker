using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #53, #168: the home page is my dashboard, with my skill progress.
public class HomePageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_home_page_shows_today_in_French_and_greets_me_by_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(name: "Enzo Muzart"));

        var page = await (await browser.Get("/")).ReadHtml();

        var today = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));
        Assert.Equal(today.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR")), page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Bienvenue, Enzo Muzart", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("/", page.QuerySelector(".topbar a.brand")!.GetAttribute("href"));
    }

    [Fact]
    public async Task A_new_athlete_sees_no_skill_achieved_and_7_to_work_on()
    {
        var page = await Home(await _app.SignedInBrowser(StubUser.Member()));

        Assert.Equal("0/34", page.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.Equal(
            ["Ring row", "Push-up", "Wall walk", "Box knee raise", "Air squat", "Single-under", "Rope climb"],
            Titles(page, "h-todo"));
        Assert.Equal("/skills/ring-row", page.QuerySelector("[aria-labelledby=h-todo] a.row")!.GetAttribute("href"));
        Assert.Equal("Tirage", page.QuerySelector("[aria-labelledby=h-todo] .muted")!.TextContent);
        Assert.Empty(Titles(page, "h-recent"));
        Assert.StartsWith("Aucun skill acquis", page.QuerySelector("[aria-labelledby=h-recent] p")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_count_and_the_5_latest_achievements_newest_first_are_only_mine()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        var token = await browser.AntiforgeryToken("/profile");
        foreach (var (key, date) in new[] { ("ring-row", "2026-01-01"), ("push-up", "2026-06-01"), ("wall-walk", "2026-02-01"), ("air-squat", "2026-05-01"), ("single-under", "2026-03-01"), ("rope-climb", "2026-04-01") })
        {
            await browser.Post($"/skills/{key}", token, ("Date", date));
        }

        var mine = await Home(browser);
        var theirs = await Home(await _app.SignedInBrowser(StubUser.Member("athlete-b", "B")));

        Assert.Equal("6/34", mine.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.Contains("Box pull-up", Titles(mine, "h-todo"));
        Assert.Equal(["Push-up", "Air squat", "Rope climb", "Single-under", "Wall walk"], Titles(mine, "h-recent"));
        Assert.Equal("1 juin 2026", mine.QuerySelector("[aria-labelledby=h-recent] .row-end")!.TextContent);
        Assert.Equal("0/34", theirs.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.DoesNotContain("Box pull-up", Titles(theirs, "h-todo"));
    }

    [Fact]
    public async Task An_achievement_of_a_skill_no_longer_in_the_tree_is_not_counted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var athlete = await db.Athletes.Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO skill_achievements (id, athlete_id, skill_key, achieved_on, created_at, updated_at) VALUES ({Guid.CreateVersion7()}, {athlete}, 'removed-skill', '2026-12-03', now(), now())",
                TestContext.Current.CancellationToken);
        }

        var page = await Home(browser);

        Assert.Equal("0/34", page.QuerySelector("[aria-labelledby=h-total] .count")!.TextContent);
        Assert.Empty(Titles(page, "h-recent"));
    }

    [Fact]
    public async Task The_home_page_is_the_same_with_or_without_records()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var before = (await (await browser.Get("/")).ReadHtml()).QuerySelector("main")!.InnerHtml;

        var token = await browser.AntiforgeryToken("/prs/new");
        var recorded = await browser.Post("/prs/new", token, ("Lift", (await LiftId("back squat")).ToString()), ("Reps", "1"), ("Load", "100"), ("Date", "2026-03-01"));
        Assert.Equal(HttpStatusCode.Redirect, recorded.StatusCode);

        var after = (await (await browser.Get("/")).ReadHtml()).QuerySelector("main")!.InnerHtml;
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task The_navigation_has_five_destinations_with_home_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var links = page.QuerySelectorAll(".mainnav a");
        Assert.Equal(["/", "/sessions", "/prs", "/skills", "/profile"], links.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Accueil", "Séances", "PRs", "Skills", "Profil"], links.Select(a => a.TextContent));
        Assert.Equal("/", Assert.Single(page.QuerySelectorAll(".mainnav a[aria-current=page]")).GetAttribute("href"));
    }

    [Theory]
    [InlineData("/sessions")]
    [InlineData("/prs")]
    [InlineData("/skills")]
    [InlineData("/profile")]
    public async Task Every_navigation_destination_opens_a_page_marked_as_current(string path)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(path, page.QuerySelector(".mainnav a[aria-current=page]")!.GetAttribute("href"));
    }

    private static List<string> Titles(IHtmlDocument page, string heading) =>
        [.. page.QuerySelectorAll($"[aria-labelledby={heading}] .row-title").Select(e => e.TextContent)];

    private static async Task<IHtmlDocument> Home(HttpClient browser)
    {
        var response = await browser.Get("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
