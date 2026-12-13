using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #29: the skills, their states and their prerequisites.
public class SkillListTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_new_athlete_sees_34_skills_in_6_families_with_7_available()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/skills");

        Assert.Equal(
            ["Tirage", "Poussée et anneaux", "Inversion", "Gainage", "Jambes", "Corde"],
            page.QuerySelectorAll(".skill-family h3").Select(h => h.TextContent));
        Assert.Equal(34, page.QuerySelectorAll(".skill-family .row").Length);
        Assert.Equal(27, page.QuerySelectorAll(".skill-family .state-badge.is-locked").Length);
        Assert.Equal(
            ["Ring row", "Push-up", "Wall walk", "Box knee raise", "Air squat", "Single-under", "Rope climb"],
            ToDo(page));
        Assert.Empty(page.QuerySelectorAll("details[open]"));
        // The state is in the text of each row, for screen readers.
        Assert.All(page.QuerySelectorAll(".skill-family .row .visually-hidden"), s => Assert.Matches("^, (Disponible|Verrouillé)$", s.TextContent));
    }

    [Fact]
    public async Task An_achievement_unlocks_what_comes_after_it_and_only_for_its_athlete()
    {
        var athleteA = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        await Achieve("ring-row");
        var athleteB = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        var mine = await Get(athleteA, "/skills");
        Assert.Contains("Box pull-up", ToDo(mine));
        Assert.Equal("depuis le 3 déc. 2026", Row(mine, "ring-row").QuerySelector(".muted")!.TextContent);
        Assert.DoesNotContain("Box pull-up", ToDo(await Get(athleteB, "/skills")));
    }

    [Fact]
    public async Task An_achievement_of_a_skill_no_longer_in_the_tree_is_not_shown()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Achieve("removed-skill");

        var page = await Get(browser, "/skills");

        Assert.Empty(page.QuerySelectorAll(".state-badge.is-achieved[href], .skill-family .state-badge.is-achieved"));
        Assert.Equal(34, page.QuerySelectorAll(".skill-family .row").Length);
    }

    [Fact]
    public async Task A_skill_page_shows_its_prerequisites_and_what_it_leads_to_with_their_states()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/ring-muscle-up");

        Assert.Equal("Ring muscle-up", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("Poussée et anneaux", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("/skills", page.QuerySelector("a.text-link")!.GetAttribute("href"));
        Assert.Equal(["Ring dip", "Chest-to-bar pull-up"], Titles(page, "h-pre"));
        Assert.Equal(["Strict ring muscle-up"], Titles(page, "h-next"));
        Assert.All(page.QuerySelectorAll(".mt-col .mt-node"), n => Assert.Contains("is-locked", n.ClassList));
        Assert.All(page.QuerySelectorAll(".mt-col .mt-node"), n => Assert.EndsWith(", Verrouillé", n.TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_prerequisite_and_next_skill_has_the_colour_of_its_own_family()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var catalogue = _app.Services.GetRequiredService<SkillCatalogue>();

        foreach (var skill in catalogue.All)
        {
            var page = await Get(browser, $"/skills/{skill.Key}");
            Assert.Contains($"family-{skill.Family}", page.QuerySelector(".mt-self")!.ClassList);
            foreach (var node in page.QuerySelectorAll(".mt-col a.mt-node"))
            {
                var other = catalogue.Get(node.GetAttribute("href")!.Split('/')[^1]);
                Assert.Contains($"family-{other.Family}", node.ParentElement!.ClassList);
                Assert.Equal(other.Family != skill.Family, node.QuerySelector(".mt-fam") is not null);
            }
        }

        var muscleUp = await Get(browser, "/skills/ring-muscle-up");
        Assert.Equal("Tirage", muscleUp.QuerySelector("a.mt-node[href='/skills/chest-to-bar-pull-up'] .mt-fam")!.TextContent);
    }

    [Fact]
    public async Task A_first_and_a_last_skill_say_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.StartsWith("Aucun prérequis", (await Get(browser, "/skills/ring-row")).QuerySelector(".mt-empty.pre")!.TextContent, StringComparison.Ordinal);
        Assert.StartsWith("Fin de branche", (await Get(browser, "/skills/toes-to-bar")).QuerySelector(".mt-empty.next")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_skill_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/skills/no-such-skill")).StatusCode);
    }

    private static List<string> ToDo(IHtmlDocument page) => Titles(page, "h-todo");

    private static List<string> Titles(IHtmlDocument page, string heading) =>
        [.. page.QuerySelectorAll($"[aria-labelledby={heading}] .row-title, [aria-labelledby={heading}] .mt-name").Select(e => e.TextContent)];

    private static IElement Row(IHtmlDocument page, string key) => page.QuerySelector($".skill-family a[href='/skills/{key}']")!;

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    /// <summary>Writes an achievement of the first athlete, as #37 will from its form.</summary>
    private async Task Achieve(string key)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var athlete = await db.Athletes.OrderBy(a => a.JoinedAt).Select(a => a.Id).FirstAsync(TestContext.Current.CancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO skill_achievements (id, athlete_id, skill_key, achieved_on, created_at, updated_at) VALUES ({Guid.CreateVersion7()}, {athlete}, {key}, '2026-12-03', now(), now())",
            TestContext.Current.CancellationToken);
    }
}
