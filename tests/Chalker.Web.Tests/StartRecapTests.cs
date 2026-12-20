using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #448, ADR 0044: the recap "Ton carnet est prêt", derived from what steps 1 and 2 saved.
public class StartRecapTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_recap_counts_declared_skills_and_prerequisites_shows_a_tile_per_skillset_and_the_maxes_at_their_date()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Tap(browser, "pulling", "bar-muscle-up");
        await Tap(browser, "pushing", "ring-dip");
        await SaveMaxes(browser, "2026-03-04", ("back-squat", "120"), ("deadlift", "150,5"));

        var page = await Get(browser, "/start/done?on=2026-03-04");

        Assert.Equal("Ton carnet est prêt", page.QuerySelector("main h1")!.TextContent);
        var title = page.QuerySelector("[role=status] .alert-title")!.TextContent;
        var detail = page.QuerySelector("[role=status] .alert-body p:not(.alert-title)")!.TextContent;
        Assert.Matches(@"^\d+ skills acquis, 2 maxes enregistrés$", title);
        var achieved = int.Parse(title.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal($"Tu en as déclaré 2 ; les {achieved - 2} autres sont leurs prérequis.", detail);

        var skills = page.QuerySelectorAll("#h-skills ~ ul.picks.picks-3 .level-tile").ToList();
        Assert.Equal(["Tirage", "Poussée et anneaux", "Inversion", "Gainage", "Jambes", "Corde", "Cardio"], skills.Select(t => t.QuerySelector(".level-tile-name")!.TextContent));
        Assert.All(skills, t => Assert.NotNull(t.QuerySelector("svg.lift-picto")));
        var pulling = skills[0];
        var bar = pulling.QuerySelector("progress.progress-bar")!;
        Assert.Equal("13", bar.GetAttribute("max"));
        Assert.Matches(@"^Tirage : \d+ skills acquis sur 13$", bar.GetAttribute("aria-label"));
        Assert.Equal($"{bar.GetAttribute("value")} sur 13", pulling.QuerySelector(".level-tile-count")!.TextContent);
        Assert.Equal("true", pulling.QuerySelector(".level-tile-count")!.GetAttribute("aria-hidden"));
        Assert.Equal("/start/skills", page.QuerySelector("a.text-link[href='/start/skills']")!.GetAttribute("href"));

        Assert.Equal("Enregistrés au 4 mars 2026.", page.QuerySelector("#h-maxes ~ p")!.TextContent);
        var maxes = page.QuerySelectorAll("#h-maxes ~ ul.picks .level-tile").ToList();
        Assert.Equal(["Back squat", "Deadlift"], maxes.Select(t => t.QuerySelector(".level-tile-name")!.TextContent));
        Assert.Equal(["120 kg", "150,5 kg"], maxes.Select(t => t.QuerySelector(".pr-cell-load")!.TextContent));
        Assert.All(maxes, t => Assert.Equal("1RM", t.QuerySelector(".pr-cell dt")!.TextContent));
        Assert.Equal("/prs", page.QuerySelector("a.text-link[href='/prs']")!.GetAttribute("href"));

        Assert.Equal("/sessions/choose", page.QuerySelector(".actionbar a.btn:not(.btn-primary)")!.GetAttribute("href"));
        Assert.Equal("/", page.QuerySelector(".actionbar a.btn-primary")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Without_a_date_the_maxes_section_is_left_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Tap(browser, "pulling", "ring-row");
        await SaveMaxes(browser, "2026-03-04", ("back-squat", "120"));

        var page = await Get(browser, "/start/done");

        Assert.Null(page.QuerySelector("#h-maxes"));
        Assert.Equal("1 skill acquis", page.QuerySelector("[role=status] .alert-title")!.TextContent);
        Assert.NotNull(page.QuerySelector("#h-skills"));
    }

    [Fact]
    public async Task Without_a_skill_the_skills_section_says_so_and_the_maxes_stay()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await SaveMaxes(browser, "2026-03-04", ("back-squat", "120"));

        var page = await Get(browser, "/start/done?on=2026-03-04");

        Assert.Equal("Aucun skill déclaré. Tu pourras les marquer depuis Skills.", page.QuerySelector("#h-skills ~ p")!.TextContent);
        Assert.Empty(page.QuerySelectorAll("#h-skills ~ ul.picks"));
        Assert.Equal("1 max enregistré", page.QuerySelector("[role=status] .alert-title")!.TextContent);
        Assert.Single(page.QuerySelectorAll("#h-maxes ~ ul.picks .level-tile"));
    }

    [Fact]
    public async Task With_neither_step_done_the_recap_leads_to_the_home_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/start/done");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_recap_shows_only_the_athletes_own_skills_and_maxes()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Lou"));
        await Tap(other, "pulling", "ring-row");
        await SaveMaxes(other, "2026-03-04", ("back-squat", "200"));
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var empty = await Get(browser, "/start/done?on=2026-03-04");
        Assert.Null(empty.QuerySelector("#h-maxes"));
        Assert.Null(empty.QuerySelector("[role=status]"));
        await Tap(browser, "pulling", "ring-row");

        var page = await Get(browser, "/start/done?on=2026-03-04");
        Assert.Equal("1 skill acquis", page.QuerySelector("[role=status] .alert-title")!.TextContent);
        Assert.Null(page.QuerySelector("#h-maxes"));
    }

    private static async Task Tap(HttpClient browser, string skillset, string skill) =>
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post($"/start/skills/{skillset}", await browser.AntiforgeryToken($"/start/skills/{skillset}"), ("skill", skill))).StatusCode);

    private static async Task SaveMaxes(HttpClient browser, string date, params (string Name, string Value)[] loads) =>
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/start/maxes", await browser.AntiforgeryToken("/start/maxes"), [.. loads, ("Date", date)])).StatusCode);

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
