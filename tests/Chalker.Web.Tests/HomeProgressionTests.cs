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

// #1006, ADR 0064 section 4: « Progression » is always shown, in three tiles; here the tile Skills and the order of the
// skillsets it follows. The tile Force is in HomePrsToTryTests and HomeRetestTests, the tile Muscles in MuscleReviewTests.
public class HomeProgressionTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_new_account_sees_the_three_tiles_each_a_link_with_its_chevron_and_the_first_skill_to_start()
    {
        var page = await Home(await _app.SignedInBrowser(StubUser.Member()));

        var section = page.QuerySelector("main section[data-home=progression]")!;
        Assert.Equal(["prog-force", "prog-skills", "prog-muscles"], section.QuerySelectorAll("ul.kpi-grid > li.card.card-link.kpi").Select(l => l.GetAttribute("data-home")!));
        Assert.All(section.QuerySelectorAll("li.kpi"), tile => Assert.NotNull(tile.QuerySelector("h3.kpi-label a.stretched + svg.kpi-chev")));
        Assert.Null(page.QuerySelector("#h-skills"));
        Assert.Null(page.QuerySelector("#h-review"));
        Assert.Null(page.QuerySelector("#h-prs"));

        var tile = Skills(page);
        Assert.Contains("family-pulling", tile.ClassName, StringComparison.Ordinal);
        Assert.Equal("0 / 67", tile.QuerySelector(".kpi-value")!.TextContent);
        Assert.Equal("→ Ring row", tile.QuerySelector(".prog-next-skill")!.TextContent);
        Assert.Equal("Tirage · pour commencer", tile.QuerySelector(".kpi-sub")!.TextContent);
        Assert.Null(tile.QuerySelector(".prog-gauge"));
        var link = tile.QuerySelector("h3 a")!;
        Assert.Equal("/skills/tree/pulling", link.GetAttribute("href"));
        Assert.Equal("Skills : 0 sur 67 acquis ; ensuite Ring row. Voir l’arbre Tirage", link.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task The_started_skill_closest_to_its_goal_comes_before_the_available_ones()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Mark(browser, "ring-row");
        await Level(browser, "box-pull-up", 2);
        await Level(browser, "box-chest-to-bar-pull-up", 3);

        var tile = Skills(await Home(browser));

        // Box pull-up 3/8 against box chest-to-bar pull-up 4/6.
        Assert.Equal("→ Box chest-to-bar pull-up", tile.QuerySelector(".prog-next-skill")!.TextContent);
        Assert.Equal("Tirage · 4/6 reps", tile.QuerySelector(".kpi-sub")!.TextContent);
        Assert.Equal(["is-done", "is-done", "is-done", ""], tile.QuerySelectorAll(".prog-gauge i").Select(i => i.ClassName ?? ""));
        Assert.EndsWith("ensuite Box chest-to-bar pull-up, 4/6 reps. Voir l’arbre Tirage", tile.QuerySelector("h3 a")!.GetAttribute("aria-label"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_next_skill_follows_my_order_of_the_skillsets_skips_a_complete_one_and_is_only_mine()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        var token = await browser.AntiforgeryToken("/skills/order");
        foreach (var move in new[] { "legs:-1", "legs:-1", "legs:-1", "legs:-1", "rope:-1", "rope:-1", "rope:-1", "rope:-1", "rope:-1" })
        {
            Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/skills/order", token, ("Move", move))).StatusCode);
        }

        Assert.Equal("/skills/tree/rope", Skills(await Home(browser)).QuerySelector("h3 a")!.GetAttribute("href"));
        Assert.Equal("→ Single-under", Skills(await Home(browser)).QuerySelector(".prog-next-skill")!.TextContent);

        await Mark(browser, "single-under", "double-under", "triple-under", "rope-pull-to-stand", "rope-foot-lock", "rope-climb", "crossover-single-under", "double-under-crossover", "legless-rope-climb", "pegboard");
        Assert.Equal("→ Air squat", Skills(await Home(browser)).QuerySelector(".prog-next-skill")!.TextContent);

        var theirs = Skills(await Home(await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"))));
        Assert.Equal("0 / 67", theirs.QuerySelector(".kpi-value")!.TextContent);
        Assert.Equal("→ Ring row", theirs.QuerySelector(".prog-next-skill")!.TextContent);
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

        Assert.Equal("/skills/tree/rope", Skills(await Home(browser)).QuerySelector("h3 a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_order_of_the_skillsets_is_reached_from_the_skills_page_and_leads_back_there()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var skills = await (await browser.Get("/skills")).ReadHtml();
        var order = await (await browser.Get("/skills/order")).ReadHtml();

        Assert.Equal("Réordonner les skillsets", skills.QuerySelector("main .title-row a[href='/skills/order']")!.GetAttribute("aria-label"));
        Assert.Equal("/skills", order.QuerySelector(".mainnav a[aria-current=page]")!.GetAttribute("href"));
        Assert.NotNull(order.QuerySelector("main .back-title a[href='/skills']"));
    }

    [Fact]
    public async Task With_every_skill_achieved_the_tile_holds_the_count_alone_and_opens_the_skills()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Home(browser);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var athlete = await db.Athletes.Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
            foreach (var skill in _app.Services.GetRequiredService<SkillCatalogue>().All)
            {
                await db.Database.ExecuteSqlAsync(
                    $"INSERT INTO skill_achievements (id, athlete_id, skill_key, achieved_on, created_at, updated_at) VALUES ({Guid.CreateVersion7()}, {athlete}, {skill.Key}, '2026-12-03', now(), now())",
                    TestContext.Current.CancellationToken);
            }
        }

        var tile = Skills(await Home(browser));

        Assert.Equal("67 / 67", tile.QuerySelector(".kpi-value")!.TextContent);
        Assert.Null(tile.QuerySelector(".prog-next-skill"));
        Assert.Equal("/skills", tile.QuerySelector("h3 a")!.GetAttribute("href"));
        Assert.Equal("Skills : 67 sur 67 acquis. Voir les skills", tile.QuerySelector("h3 a")!.GetAttribute("aria-label"));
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

        Assert.Equal("0 / 67", Skills(await Home(browser)).QuerySelector(".kpi-value")!.TextContent);
    }

    private static IElement Skills(IHtmlDocument page) => page.QuerySelector("main li[data-home=prog-skills]")!;

    private async Task Mark(HttpClient browser, params string[] keys)
    {
        foreach (var key in keys)
        {
            await Level(browser, key, _app.Services.GetRequiredService<SkillCatalogue>().Get(key).Levels.Count);
        }
    }

    /// <summary>Saves a skill at a position of its slider: 1 is its first level.</summary>
    private static async Task Level(HttpClient browser, string key, int position)
    {
        var response = await browser.Post($"/skills/{key}", await browser.AntiforgeryToken("/profile"), ("Position", position.ToString(CultureInfo.InvariantCulture)), ("Date", "2026-03-01"), ("Confirmed", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<IHtmlDocument> Home(HttpClient browser)
    {
        var response = await browser.Get("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
