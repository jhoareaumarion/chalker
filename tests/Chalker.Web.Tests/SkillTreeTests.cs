using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #41: the skills drawn as a tree, one skillset at a time (ADR 0023).
public class SkillTreeTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_tree_opens_on_the_first_skillset_with_a_link_to_each()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/skills/tree");

        var links = page.QuerySelectorAll(".picker-row a").ToList();
        Assert.Equal(
            ["/skills/tree/pulling", "/skills/tree/pushing", "/skills/tree/inversion", "/skills/tree/core", "/skills/tree/legs", "/skills/tree/rope", "/skills/tree/cardio"],
            links.Select(a => a.GetAttribute("href")));
        Assert.Equal("page", links[0].GetAttribute("aria-current"));
        Assert.Equal("Tirage 0/13 acquis", links[0].TextContent);
        Assert.Equal("0 100", links[0].QuerySelector(".ring-value")!.GetAttribute("stroke-dasharray"));
        Assert.Equal(7, page.QuerySelectorAll(".picker-dots > i").Length);
        Assert.Equal("family-pulling is-current", page.QuerySelector(".picker-dots i")!.ClassName);
        Assert.Equal(18, Nodes(page).Count);
        Assert.Equal("320", page.QuerySelector("svg.tree")!.GetAttribute("width"));
    }

    [Fact]
    public async Task The_skillsets_show_the_65_skills_and_every_link()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var drawn = new HashSet<string>();
        foreach (var skillset in new[] { "pulling", "pushing", "inversion", "core", "legs", "rope", "cardio" })
        {
            drawn.UnionWith(Nodes(await Get(browser, $"/skills/tree/{skillset}")).Where(n => !n.ClassList.Contains("is-ref")).Select(n => n.GetAttribute("href")!));
        }

        var whole = await Get(browser, "/skills/tree/all");

        Assert.Equal(65, drawn.Count);
        Assert.Equal(65, Nodes(whole).Count);
        Assert.Equal(68, whole.QuerySelectorAll("svg.tree path.edge").Length);
    }

    [Fact]
    public async Task Each_skillset_has_its_colour_and_a_reference_keeps_its_own()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/tree/pulling");
        var css = await (await browser.Get("/css/chalker.css")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var chips = page.QuerySelectorAll(".picker-row a").ToList();
        Assert.All(chips, a => Assert.Equal($"family-{a.GetAttribute("href")!.Split('/')[^1]}", a.ClassName));
        Assert.All(chips, a => Assert.Contains($".{a.ClassName} {{ --family:", css));
        Assert.True(page.QuerySelector("a.node[href='/skills/ring-row']")!.ClassList.Contains("family-pulling"));
        Assert.All(
            Nodes(page).Where(n => n.ClassList.Contains("is-ref")),
            n => Assert.Contains($"family-{n.GetAttribute("href")!.Split('/')[^1]}", n.ClassList));
    }

    [Fact]
    public async Task Each_node_names_its_state_and_opens_its_skill()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");
        await browser.Post("/skills/ring-row", token, ("Position", "5"), ("Date", "2026-06-01"));

        var page = await Get(browser, "/skills/tree/pulling");

        var ringRow = page.QuerySelector("a.node[href='/skills/ring-row']")!;
        Assert.Equal("Ring row : Acquis, 10 reps d'affilée", ringRow.GetAttribute("aria-label"));
        Assert.Equal("10 reps", ringRow.QuerySelector("text.goal")!.TextContent);
        Assert.True(ringRow.ClassList.Contains("is-achieved"));
        Assert.True(page.QuerySelector("a.node[href='/skills/box-pull-up']")!.ClassList.Contains("is-available"));
        Assert.True(page.QuerySelector("a.node[href='/skills/strict-pull-up']")!.ClassList.Contains("is-locked"));
    }

    [Fact]
    public async Task Ring_muscle_up_shows_both_links_and_refers_to_the_other_skillset()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/skills/tree/pushing");

        var references = page.QuerySelectorAll("a.node.is-ref");
        Assert.Equal(
            ["Bar muscle-up : Verrouillé, skillset Tirage", "Chest-to-bar pull-up : Verrouillé, skillset Tirage", "Pike push-up : Verrouillé, skillset Inversion", "Strict chest-to-bar pull-up : Verrouillé, skillset Tirage"],
            references.Select(r => r.GetAttribute("aria-label")).Order(StringComparer.Ordinal));
        // 7 links in the skillset, 2 from Tirage, 1 to Tirage and 1 to Inversion.
        Assert.Equal(11, page.QuerySelectorAll("svg.tree path.edge").Length);
    }

    [Fact]
    public async Task Skills_opens_on_the_tree_with_no_list_to_switch_to()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/skills");

        Assert.Equal(18, Nodes(page).Count);
        Assert.Empty(page.QuerySelectorAll(".tabs, main .list"));
    }

    [Fact]
    public async Task An_unknown_skillset_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/skills/tree/swimming")).StatusCode);
    }

    private static List<IElement> Nodes(IHtmlDocument page) => [.. page.QuerySelectorAll("svg.tree a.node")];

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
