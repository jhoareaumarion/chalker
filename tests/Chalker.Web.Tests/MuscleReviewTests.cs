using System.Globalization;
using AngleSharp.Dom;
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
    public async Task The_home_tile_shows_the_muscles_to_strengthen_by_priority_and_opens_the_review()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 0);

        var page = await (await browser.Get("/")).ReadHtml();

        var section = page.QuerySelector("[aria-labelledby=h-review]")!;
        Assert.Equal("Bilan musculaire Provisoire", section.QuerySelector("h2")!.TextContent);
        Assert.Equal(["/muscles", "/muscles"], section.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        Assert.NotNull(section.QuerySelector("svg.bodymap.map-priority"));
        Assert.Equal(
            [
                "Priorité haute: Mollets, Abdominaux, Grand dorsal, Trapèzes, Pectoraux, Épaules, Biceps, Triceps, Avant-bras",
                "Priorité faible: Ischio-jambiers, Lombaires",
            ],
            section.QuerySelectorAll(".tile-block").Select(b => $"{b.QuerySelector(".tile-label")!.TextContent}: {string.Join(", ", b.QuerySelectorAll("li").Select(li => li.TextContent))}"));
        Assert.Contains("une suggestion, pas une mesure", section.QuerySelector("p.muted")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("Calculé sur 7 jours d'historique", section.QuerySelector("p.muted")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("#muscles-h"));
    }

    [Fact]
    public async Task The_home_tile_is_not_provisional_after_21_days_and_names_what_was_neglected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 25);

        var section = (await (await browser.Get("/")).ReadHtml()).QuerySelector("[aria-labelledby=h-review]")!;

        Assert.Equal("Bilan musculaire", section.QuerySelector("h2")!.TextContent);
        Assert.Equal(["Priorité haute"], section.QuerySelectorAll(".tile-label").Select(l => l.TextContent));
        Assert.Equal(13, section.QuerySelectorAll(".tile-block li").Length);
    }

    [Fact]
    public async Task Without_a_done_session_the_home_tile_says_to_record_one_and_has_no_map()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/")).ReadHtml();

        var section = page.QuerySelector("[aria-labelledby=h-review]")!;
        Assert.Contains("Enregistre une première séance pour obtenir un bilan.", section.TextContent, StringComparison.Ordinal);
        Assert.Null(section.QuerySelector("svg"));
    }

    [Fact]
    public async Task Each_muscle_lists_its_sessions_with_the_movements_that_worked_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 1);
        await LogSquats(browser, age: 3);

        var page = await (await browser.Get("/muscles")).ReadHtml();

        var quads = page.QuerySelector("#m-quads")!;
        Assert.Equal("2", quads.QuerySelector(".choice-group-count")!.TextContent);
        Assert.Equal(2, quads.QuerySelectorAll(":scope > ul > li").Length);
        Assert.All(quads.QuerySelectorAll(":scope > ul > li > a"), a => Assert.Matches("^/sessions/[0-9a-f-]{36}/edit$", a.GetAttribute("href")!));
        Assert.Equal(["Back squat principal", "Back squat principal"], quads.QuerySelectorAll("li li").Select(li => li.TextContent.Trim()));
        Assert.Equal(["Back squat secondaire", "Back squat secondaire"], page.QuerySelectorAll("#m-hamstrings li li").Select(li => li.TextContent.Trim()));
        Assert.Equal("0", page.QuerySelector("#m-pecs .choice-group-count")!.TextContent);
        Assert.Contains("Aucune séance sur les 21 derniers jours.", page.QuerySelector("#m-pecs")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_most_recent_session_comes_first_and_an_old_one_is_left_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 25);
        await LogSquats(browser, age: 5);
        await LogSquats(browser, age: 2);

        var links = (await (await browser.Get("/muscles")).ReadHtml()).QuerySelectorAll("#m-quads > ul > li > a").Select(a => a.TextContent).ToList();

        var date = (int age) => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).AddDays(-age).ToString("dddd d MMMM", CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal(2, links.Count);
        Assert.StartsWith(date(2), links[0], StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(date(5), links[1], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_review_is_titled_and_leads_back_to_the_home_page()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/muscles")).ReadHtml();

        Assert.Equal("Bilan musculaire", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("/", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Without_a_done_session_the_review_says_to_record_one_and_draws_no_map()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/muscles")).ReadHtml();

        Assert.Contains("Enregistre une première séance pour obtenir un bilan.", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("main svg.bodymap"));
    }

    [Fact]
    public async Task Without_a_fatigued_muscle_the_fatigue_says_so_and_draws_no_map()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 10);

        var page = await (await browser.Get("/muscles")).ReadHtml();

        var fatigue = page.QuerySelector("[aria-labelledby=fatigue-h]")!;
        Assert.Equal("Fatigue estimée", fatigue.QuerySelector("h2")!.TextContent);
        Assert.Contains("Aucune fatigue estimée sur les 7 derniers jours.", fatigue.TextContent, StringComparison.Ordinal);
        Assert.Single(page.QuerySelectorAll("main svg.bodymap"));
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
        Assert.NotNull(page.QuerySelector("[aria-labelledby=fatigue-muscles-h] svg.bodymap"));
    }

    [Fact]
    public async Task The_volume_of_a_first_day_is_over_a_week_and_provisional()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 0);

        var page = await (await browser.Get("/muscles")).ReadHtml();

        Assert.Equal(
            ["Élevé: Quadriceps, fessiers", "Moyen: Ischio-jambiers, lombaires", "Aucun: Mollets, abdominaux, grand dorsal, trapèzes, pectoraux, épaules, biceps, triceps, avant-bras"],
            Rows(page, "volume"));
        Assert.Contains("Calculé sur 7 jours d'historique", page.QuerySelector("main .card .tag")!.ParentElement!.TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.QuerySelector("[aria-labelledby=volume-muscles-h] svg.bodymap.map-volume"));
    }

    [Fact]
    public async Task The_volume_is_the_average_per_week_over_the_days_since_my_first_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 10);

        // 11 days of history: a score of 10 is 6.4 a week, 5 is 3.2.
        Assert.Equal(["Moyen: Quadriceps, fessiers", "Faible: Ischio-jambiers, lombaires"], Rows(await (await browser.Get("/muscles")).ReadHtml(), "volume").Take(2));
    }

    [Fact]
    public async Task A_session_older_than_21_days_does_not_count_and_the_volume_is_no_longer_provisional()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await LogSquats(browser, age: 25);

        var page = await (await browser.Get("/muscles")).ReadHtml();

        Assert.Equal(["Aucun: Quadriceps, fessiers, ischio-jambiers, mollets, lombaires, abdominaux, grand dorsal, trapèzes, pectoraux, épaules, biceps, triceps, avant-bras"], Rows(page, "volume"));
        Assert.Null(page.QuerySelector("main .card .tag"));
    }

    [Fact]
    public async Task Another_athletes_sessions_do_not_count_for_me()
    {
        await LogSquats(await _app.SignedInBrowser(StubUser.Member("athlete-a", "A")), age: 0);

        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));
        Assert.Empty(await Levels(other));
        Assert.Contains("Enregistre une première séance", (await (await other.Get("/muscles")).ReadHtml()).QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Null((await (await other.Get("/")).ReadHtml()).QuerySelector("[aria-labelledby=h-review] svg"));
        Assert.Empty((await (await other.Get("/muscles")).ReadHtml()).QuerySelectorAll("#m-quads li"));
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

    private static IEnumerable<string> Rows(IParentNode page, string card) =>
        [.. page.QuerySelectorAll($"[aria-labelledby={card}-muscles-h] .muscle-levels > div").Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}")];

    private static async Task<IEnumerable<string>> Levels(HttpClient browser) =>
        [.. (await (await browser.Get("/muscles")).ReadHtml()).QuerySelectorAll("[aria-labelledby=fatigue-muscles-h] .muscle-levels > div")
            .Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}")];
}
