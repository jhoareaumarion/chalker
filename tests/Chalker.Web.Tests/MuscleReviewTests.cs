using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #374, #386: the home tile opens the muscle review, which shows how fatigued each muscle is from the last 7 days.
public class MuscleReviewTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_home_page_has_a_tile_that_opens_the_review_and_no_map()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 0);

        var page = await (await browser.Get("/")).ReadHtml();

        var section = page.QuerySelector("[aria-labelledby=h-review]")!;
        Assert.Equal("Bilan musculaire", section.QuerySelector("h2")!.TextContent);
        Assert.Equal(["/muscles", "/muscles"], section.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        Assert.Null(page.QuerySelector("main svg.bodymap"));
        Assert.Null(page.QuerySelector("#muscles-h"));
    }

    [Fact]
    public async Task The_review_is_titled_and_leads_back_to_the_home_page()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/muscles")).ReadHtml();

        Assert.Equal("Bilan musculaire", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("/", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Without_a_session_the_page_says_that_no_fatigue_is_estimated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/muscles")).ReadHtml();

        Assert.Equal("Fatigue estimée", page.QuerySelector("#muscles-h")!.TextContent);
        Assert.Contains("Aucune fatigue estimée sur les 7 derniers jours.", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("main svg.bodymap"));
    }

    [Theory]
    [InlineData(0, "Élevée: Quadriceps, fessiers", "Modérée: Ischio-jambiers, lombaires")]
    [InlineData(1, "Modérée: Quadriceps, fessiers", "Légère: Ischio-jambiers, lombaires")]
    [InlineData(2, "Légère: Quadriceps, fessiers")]
    public async Task The_map_shows_my_fatigue_which_fades_with_the_days(int age, params string[] levels)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age);

        Assert.Equal(levels, await Levels(browser));
        var page = await (await browser.Get("/muscles")).ReadHtml();
        Assert.NotNull(page.QuerySelector("main svg.bodymap"));
    }

    [Fact]
    public async Task Another_athletes_sessions_do_not_count_for_me()
    {
        await LogSquats(await _app.SignedInBrowser(StubUser.Member("athlete-a", "A")), age: 0);

        Assert.Empty(await Levels(await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"))));
    }

    [Fact]
    public async Task A_planned_session_does_not_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 0, "/sessions/plan?skill=ring-row");

        Assert.Empty(await Levels(browser));
    }

    private async Task LogSquats(HttpClient browser, int age, string path = "/sessions/new")
    {
        var date = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).AddDays(-age);
        await using var scope = _app.Services.CreateAsyncScope();
        var squat = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == "back squat").Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
        var token = await browser.AntiforgeryToken(path);
        var response = await browser.Post(path, token,
        [
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", squat.ToString()),
            .. Enumerable.Range(0, 10).SelectMany(i => new[] { ($"Parts[0].Sets[{i}].Reps", "5"), ($"Parts[0].Sets[{i}].Load", "80") }),
        ]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<IEnumerable<string>> Levels(HttpClient browser) =>
        [.. (await (await browser.Get("/muscles")).ReadHtml()).QuerySelectorAll("main .muscle-levels > div")
            .Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}")];
}
