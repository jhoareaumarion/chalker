using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #53, #168, #176: the home page is my dashboard; its first section is my skills.
public class HomePageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Today_comes_right_after_the_greeting_with_the_button_that_starts_a_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var today = page.QuerySelector("main section[aria-labelledby=h-today]")!;
        Assert.Equal("Aujourd’hui", today.QuerySelector("h2#h-today")!.TextContent);
        Assert.Equal("Rien de prévu aujourd’hui.", today.QuerySelector("p.muted")!.TextContent);
        var button = today.QuerySelector("a.btn.btn-primary.btn-block")!;
        Assert.Equal("Faire une séance", button.TextContent.Trim());
        Assert.Equal("/sessions/choose", button.GetAttribute("href"));
        Assert.True(button.HasAttribute("data-new-session"));
        Assert.Contains("#i-plus", button.QuerySelector("use")!.GetAttribute("href"));
        Assert.Same(today, page.QuerySelector("main h1")!.ParentElement!.NextElementSibling);
        // Without photo reading there is no sheet: the link leads to the choice page.
        Assert.Null(page.QuerySelector("[data-sheet]"));
        var choice = await (await browser.Get("/sessions/choose")).ReadHtml();
        Assert.Equal("Nouvelle séance", choice.QuerySelector("main h1")!.TextContent);
    }

    [Fact]
    public async Task With_photo_reading_the_home_page_has_the_same_sheet_as_the_sessions_list()
    {
        _app.Settings["Chalker:PhotoReading:BaseUrl"] = "https://llm.test";
        _app.Settings["Chalker:PhotoReading:ApiKey"] = "test-key";
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var home = await (await browser.Get("/")).ReadHtml();
        var list = await (await browser.Get("/sessions")).ReadHtml();

        string[] Rows(IDocument page) => [.. page.QuerySelectorAll("[data-sheet] .row-title").Select(t => t.TextContent)];
        Assert.Equal(["Benchmark", "Personnalisée", "Prendre le tableau en photo", "Choisir une photo"], Rows(home));
        Assert.Equal(Rows(list), Rows(home));
        Assert.Equal("/sessions/choose", home.QuerySelector("[data-new-session]")!.GetAttribute("href"));
    }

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
    public async Task The_skills_section_comes_first_with_one_tile_per_skillset()
    {
        var page = await Home(await _app.SignedInBrowser(StubUser.Member()));

        Assert.Equal("Skills 0/65 acquis", page.QuerySelector("#h-skills")!.TextContent);
        Assert.Equal(
            ["/skills/tree/pulling", "/skills/tree/pushing", "/skills/tree/inversion", "/skills/tree/core", "/skills/tree/legs", "/skills/tree/rope", "/skills/tree/cardio"],
            page.QuerySelectorAll("[aria-labelledby=h-skills] a.family-tile").Select(a => a.GetAttribute("href")));
        Assert.Equal("Tirage", Tile(page, "pulling").QuerySelector(".family-tile-name")!.TextContent);
        Assert.Equal("0/13 acquis", Tile(page, "pulling").QuerySelector(".ring-count")!.TextContent);
    }

    [Fact]
    public async Task A_new_athlete_has_no_level_yet_and_the_first_skill_of_each_skillset_to_work_on()
    {
        var page = await Home(await _app.SignedInBrowser(StubUser.Member()));

        Assert.All(page.QuerySelectorAll("[aria-labelledby=h-skills] .family-tile"), tile => Assert.Equal("Pas encore", tile.QuerySelector(".tile-none")!.TextContent));
        Assert.Equal(["Ring row"], Names(page, "pulling", "is-available"));
        Assert.Equal(["Single-under", "Lay-to-stand rope pull", "Rope foot lock"], Names(page, "rope", "is-available"));
    }

    [Fact]
    public async Task My_level_is_the_top_of_each_branch_and_only_mine()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        await Mark(browser, "ring-row", "box-pull-up", "wall-walk");

        var mine = await Home(browser);
        var theirs = await Home(await _app.SignedInBrowser(StubUser.Member("athlete-b", "B")));

        Assert.Equal("Skills 3/65 acquis", mine.QuerySelector("#h-skills")!.TextContent);
        Assert.Equal(["Box pull-up"], Names(mine, "pulling", "is-achieved"));
        Assert.Equal(["Single-leg box pull-up", "Box chest-to-bar pull-up"], Names(mine, "pulling", "is-available"));
        Assert.Equal("2/13 acquis", Tile(mine, "pulling").QuerySelector(".ring-count")!.TextContent);
        Assert.Equal(["Wall walk"], Names(mine, "inversion", "is-achieved"));
        Assert.Equal(["Knee push-up"], Names(mine, "pushing", "is-available"));
        Assert.Empty(Names(theirs, "pulling", "is-achieved"));
        Assert.Equal(["Ring row"], Names(theirs, "pulling", "is-available"));
    }

    [Fact]
    public async Task A_skillset_with_every_skill_achieved_has_nothing_left_to_work_on()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Mark(browser, "air-squat", "box-pistol-squat", "pistol-squat");

        var page = await Home(browser);

        Assert.Equal(["Pistol squat"], Names(page, "legs", "is-achieved"));
        Assert.Equal("Skillset complet", Tile(page, "legs").QuerySelector(".tile-none")!.TextContent);
    }

    [Fact]
    public async Task An_achievement_of_a_skill_no_longer_in_the_tree_is_ignored()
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

        Assert.Equal("Skills 0/65 acquis", page.QuerySelector("#h-skills")!.TextContent);
        Assert.Empty(page.QuerySelectorAll(".tile-names.is-achieved"));
    }

    [Fact]
    public async Task I_choose_the_order_of_the_skillsets_and_it_is_only_mine()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        Assert.NotNull((await Home(browser)).QuerySelector("[aria-labelledby=h-skills] a[href='/skills/order']"));
        var token = await browser.AntiforgeryToken("/skills/order");

        var moved = await browser.Post("/skills/order", token, ("Move", "rope:-1"));
        await browser.Post("/skills/order", token, ("Move", "pulling:1"));

        Assert.Equal(HttpStatusCode.Redirect, moved.StatusCode);
        Assert.Equal(["pushing", "pulling", "inversion", "core", "rope", "legs", "cardio"], Order(await Home(browser)));
        Assert.Equal(["pulling", "pushing", "inversion", "core", "legs", "rope", "cardio"], Order(await Home(await _app.SignedInBrowser(StubUser.Member("athlete-b", "B")))));
    }

    // #350: the keys and the column did not change when families became skillsets.
    [Fact]
    public async Task An_order_saved_when_skillsets_were_families_still_applies()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Home(browser);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
                .ExecuteSqlAsync($"update athletes set family_order = array['rope', 'core']", TestContext.Current.CancellationToken);
        }

        Assert.Equal(["rope", "core", "pulling", "pushing", "inversion", "legs", "cardio"], Order(await Home(browser)));
    }

    [Theory]
    [InlineData("pulling:-1")]
    [InlineData("cardio:1")]
    [InlineData("pulling:2")]
    [InlineData("unknown:1")]
    [InlineData("pulling")]
    public async Task A_move_that_leads_nowhere_is_refused(string move)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/skills/order", await browser.AntiforgeryToken("/skills/order"), ("Move", move));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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

    private static List<string> Order(IHtmlDocument page) =>
        [.. page.QuerySelectorAll("[aria-labelledby=h-skills] a.family-tile").Select(a => a.GetAttribute("href")!.Split('/')[^1])];

    private static IElement Tile(IHtmlDocument page, string skillset) =>
        page.QuerySelector($"[aria-labelledby=h-skills] li.family-{skillset} a.family-tile")!;

    private static List<string> Names(IHtmlDocument page, string skillset, string state) =>
        [.. Tile(page, skillset).QuerySelectorAll($".tile-names.{state} li").Select(e => e.TextContent)];

    private async Task Mark(HttpClient browser, params string[] keys)
    {
        var token = await browser.AntiforgeryToken("/profile");
        foreach (var key in keys)
        {
            var goal = _app.Services.GetRequiredService<SkillCatalogue>().Get(key).Levels.Count;
            await browser.Post($"/skills/{key}", token, ("Position", goal.ToString(CultureInfo.InvariantCulture)), ("Date", "2026-03-01"));
        }
    }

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
