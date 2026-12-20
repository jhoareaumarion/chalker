using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #704, ADR 0052: « Nouvelle séance » asks the kind of session, then the WOD: pages of plain links that store nothing.
public class ChooseSessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_kind_page_has_a_section_to_enter_and_a_section_prepared_by_Chalker()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/choose")).ReadHtml();

        Assert.Equal("Nouvelle séance", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        Assert.Equal("Quel type de séance\u202f?", page.QuerySelector("main h1")!.TextContent.Trim());
        var sections = page.QuerySelectorAll("main section");
        Assert.Equal(["Ta séance", "Séance proposée"], sections.Select(s => s.QuerySelector("h2")!.TextContent));
        Assert.Equal(["Faite ou à venir, tu la saisis.", "Chalker te la prépare, tu l’ajustes."], sections.Select(s => s.QuerySelector("p.muted")!.TextContent));
        Assert.Equal(["WOD", "Renfo libre"], sections[0].QuerySelectorAll("a.pick .pick-name").Select(n => n.TextContent));
        Assert.Equal(["/sessions/choose/wod", "/sessions/new/steps?type=accessory"], sections[0].QuerySelectorAll("a.pick").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Renfo Haltéro", "Renfo Skill", "PR"], sections[1].QuerySelectorAll("a.pick .pick-name").Select(n => n.TextContent));
        Assert.Equal(["/prs/renfo", "/skills/renfo", "/prs/session"], sections[1].QuerySelectorAll("a.pick").Select(a => a.GetAttribute("href")));
        Assert.Equal(["AMRAP, For Time ou EMOM", "Saisir le renfo de ton choix", "Faire monter 1 ou 2 PR", "Progresser sur tes skills", "Tenter un PR sur 1 à 3 lifts"], page.QuerySelectorAll(".pick-note").Select(n => n.TextContent));
        Assert.All(page.QuerySelectorAll("a.pick"), AssertFigure);
        // The row on a bench of the mockup, not the barbell row.
        Assert.NotNull(sections[0].QuerySelectorAll("a.pick")[1].QuerySelector("path[d='M30 45V35H41V45']"));
        Assert.Empty(page.QuerySelectorAll("main form, main button, main input, main dialog"));
    }

    [Fact]
    public async Task Without_photo_reading_the_wod_choice_is_the_benchmark_catalogue_or_the_free_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/choose/wod")).ReadHtml();

        Assert.Equal("Nouvelle séance · WOD", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        Assert.Equal("Quel WOD\u202f?", page.QuerySelector("main h1")!.TextContent.Trim());
        var picks = page.QuerySelectorAll("main a.pick");
        Assert.Equal(["Benchmark", "Libre"], picks.Select(r => r.QuerySelector(".pick-name")!.TextContent));
        Assert.Equal(["Fran, Cindy… dans ta version", "Ton WOD, comme au tableau"], picks.Select(r => r.QuerySelector(".pick-note")!.TextContent));
        Assert.Equal(["/sessions/benchmarks", "/sessions/new/steps"], picks.Select(r => r.GetAttribute("href")));
        Assert.All(picks, AssertFigure);
        Assert.Empty(page.QuerySelectorAll("main form, main button, main input"));
    }

    [Theory]
    [InlineData("", "/")]
    [InlineData("?from=sessions", "/sessions")]
    [InlineData("?from=prs", "/")]
    public async Task The_back_arrow_and_the_tab_are_those_of_the_page_the_athlete_came_from(string query, string home)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var carried = home == "/" ? "" : "?from=sessions";

        var kind = await (await browser.Get("/sessions/choose" + query)).ReadHtml();
        var wod = await (await browser.Get("/sessions/choose/wod" + query)).ReadHtml();

        Assert.Equal(home, kind.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Equal("/sessions/choose" + carried, wod.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.All([kind, wod], p => Assert.Equal(home, p.QuerySelector("nav.mainnav a[aria-current=page]")!.GetAttribute("href")));
        Assert.Equal("/sessions/choose/wod" + carried, kind.QuerySelector("main a.pick")!.GetAttribute("href"));
        Assert.Equal(["/sessions/benchmarks" + carried, "/sessions/new/steps" + carried], wod.QuerySelectorAll("main a.pick").Select(a => a.GetAttribute("href")));
        // The steps and the session form lead back the same way, and the page without script to that form.
        var steps = await (await browser.Get("/sessions/new/steps" + query)).ReadHtml();
        Assert.Equal("/sessions/choose/wod" + carried, steps.QuerySelector("[data-step=type] .back-title a")!.GetAttribute("href"));
        Assert.Equal("/sessions/new" + carried, steps.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.Equal("/sessions/new" + carried, steps.QuerySelector("[data-long-draft] a")!.GetAttribute("href"));
        var free = await (await browser.Get("/sessions/new" + query)).ReadHtml();
        Assert.Equal("/sessions/choose/wod" + carried, free.QuerySelector("main .back-title a")!.GetAttribute("href"));
    }

    [Theory]
    [InlineData("/sessions/plan/kind", "/sessions/choose")]
    [InlineData("/sessions/plan/wod", "/sessions/choose/wod")]
    public async Task The_old_addresses_lead_to_the_new_pages(string old, string page)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get(old);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(page, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_choice_pages_and_their_old_addresses_ask_for_sign_in_without_a_session()
    {
        foreach (var path in new[] { "/sessions/choose", "/sessions/choose/wod", "/sessions/plan/kind", "/sessions/plan/wod" })
        {
            var response = await _app.CreateBrowser().Get(path);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), response.Headers.Location!.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>Each tile has its figure of the sprite, decorative (aria-hidden), drawn as the mockup draws it.</summary>
    private static void AssertFigure(AngleSharp.Dom.IElement pick)
    {
        var figure = pick.QuerySelector("svg.lift-picto")!;
        Assert.Equal("true", figure.GetAttribute("aria-hidden"));
        Assert.NotEmpty(figure.QuerySelectorAll("path, circle"));
    }
}
