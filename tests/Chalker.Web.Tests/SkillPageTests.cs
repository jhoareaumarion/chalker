using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #29: a skill, its state and its prerequisites.
public class SkillPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_skill_page_shows_its_prerequisites_and_what_it_leads_to_with_their_states()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/ring-muscle-up");

        Assert.Equal("Ring muscle-up", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("Poussée et anneaux", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("/skills/tree/pushing", page.QuerySelector("a.text-link")!.GetAttribute("href"));
        Assert.Equal(["Ring dip", "Chest-to-bar pull-up"], Titles(page, "h-pre"));
        Assert.Equal(["Strict ring muscle-up"], Titles(page, "h-next"));
        Assert.All(page.QuerySelectorAll(".mt-col .mt-node"), n => Assert.Contains("is-locked", n.ClassList));
        Assert.All(page.QuerySelectorAll(".mt-col .mt-node"), n => Assert.EndsWith(", Verrouillé", n.TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_prerequisite_and_next_skill_has_the_colour_of_its_own_skillset()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var catalogue = _app.Services.GetRequiredService<SkillCatalogue>();

        foreach (var skill in catalogue.All)
        {
            var page = await Get(browser, $"/skills/{skill.Key}");
            Assert.Contains($"family-{skill.Skillset}", page.QuerySelector(".mt-self")!.ClassList);
            foreach (var node in page.QuerySelectorAll(".mt-col a.mt-node"))
            {
                var other = catalogue.Get(node.GetAttribute("href")!.Split('/')[^1]);
                Assert.Contains($"family-{other.Skillset}", node.ParentElement!.ClassList);
                Assert.Equal(other.Skillset != skill.Skillset, node.QuerySelector(".mt-fam") is not null);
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
    public async Task A_skill_page_lists_the_movements_that_build_towards_it_without_their_evidence()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/ring-row");

        var section = page.QuerySelector("[aria-labelledby=h-sup]")!;
        Assert.Equal("Renfo suggéré", section.QuerySelector("h2")!.TextContent);
        Assert.Equal(["DB Row", "Pendlay row", "Barbell row", "KB Row", "Bicep curl"], section.QuerySelectorAll("li").Select(l => l.TextContent));
    }

    [Fact]
    public async Task An_unknown_skill_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/skills/no-such-skill")).StatusCode);
    }

    private static List<string> Titles(IHtmlDocument page, string heading) =>
        [.. page.QuerySelectorAll($"[aria-labelledby={heading}] .row-title, [aria-labelledby={heading}] .mt-name").Select(e => e.TextContent)];

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
