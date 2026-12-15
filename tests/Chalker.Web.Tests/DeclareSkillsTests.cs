using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #446, ADR 0044: step 1 of the first arrival, the skill trees in declaration mode.
public class DeclareSkillsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Step_1_shows_the_instructions_the_picker_one_tree_and_the_legend_with_a_button_per_skill()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/start/skills");

        Assert.Equal("Étape 1 sur 2", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Tes skills", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal(
            ["/start/skills/pulling", "/start/skills/pushing", "/start/skills/inversion", "/start/skills/core", "/start/skills/legs", "/start/skills/rope", "/start/skills/cardio"],
            page.QuerySelectorAll(".picker-row a").Select(a => a.GetAttribute("href")));
        Assert.Equal("page", page.QuerySelector(".picker-row a")!.GetAttribute("aria-current"));
        Assert.NotNull(page.QuerySelector("ul.legend"));

        var form = page.QuerySelector("form.tree-fit")!;
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        var buttons = form.QuerySelectorAll("svg.tree button[name=skill]").ToList();
        Assert.Equal(13, buttons.Count);
        var ringRow = form.QuerySelector("button[value=ring-row]")!;
        Assert.Equal("submit", ringRow.GetAttribute("type"));
        Assert.Equal("n-ring-row", ringRow.Id);
        Assert.Equal("Ring row\u00A0: Disponible, 10 reps d'affilée", ringRow.GetAttribute("aria-label"));
        Assert.Empty(form.QuerySelectorAll("svg.tree a.node:not(.is-ref)"));
        Assert.Equal("/start/maxes", page.QuerySelector(".actionbar a.btn-primary")!.GetAttribute("href"));
    }

    [Fact]
    public async Task A_reference_node_opens_that_skillset_in_step_1_and_declares_nothing()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/start/skills/pulling");

        var references = page.QuerySelectorAll("svg.tree a.node.is-ref").Select(a => a.GetAttribute("href")).ToList();
        Assert.NotEmpty(references);
        Assert.All(references, href => Assert.StartsWith("/start/skills/", href, StringComparison.Ordinal));
        Assert.Empty(page.QuerySelectorAll("svg.tree a.node.is-ref button"));
    }

    [Fact]
    public async Task Tapping_a_locked_skill_marks_it_with_its_prerequisites_in_every_skillset_dated_today()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var today = await Today(browser);

        var response = await Tap(browser, "pulling", "bar-muscle-up");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        Assert.StartsWith("/start/skills/pulling?", location, StringComparison.Ordinal);
        Assert.EndsWith("#n-bar-muscle-up", location, StringComparison.Ordinal);
        var achieved = await Achievements();
        Assert.Contains(achieved, a => a.Key == "bar-muscle-up");
        Assert.Contains(achieved, a => a.Key == "bar-dip");
        Assert.Contains(achieved, a => a.Key == "ring-row");
        Assert.All(achieved, a => Assert.Equal(today, a.On));

        var page = await Get(browser, location);
        var others = achieved.Count - 1;
        Assert.Equal("Bar muscle-up acquis !", page.QuerySelector("[role=status] .alert-title")!.TextContent);
        Assert.Matches($"^Avec ses {others} prérequis, dont \\d+ dans d’autres skillsets\\.$", page.QuerySelector("[role=status] .alert-body p:not(.alert-title)")!.TextContent);
        Assert.Equal("Bar muscle-up\u00A0: Acquis, 2 reps d'affilée", page.QuerySelector("button[value=bar-muscle-up]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task A_started_skill_tapped_becomes_achieved_and_keeps_its_note()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");
        await browser.Post("/skills/ring-row", token, ("Position", "2"), ("Date", "2026-06-01"), ("Note", "Pieds au sol"));

        await Tap(browser, "pulling", "ring-row");

        var ringRow = Assert.Single(await Achievements());
        Assert.Equal(10, ringRow.Level);
        Assert.Equal("Pieds au sol", ringRow.Note);
    }

    [Fact]
    public async Task Tapping_an_achieved_skill_removes_it_with_every_achieved_skill_that_depends_on_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Tap(browser, "pushing", "ring-muscle-up");
        var before = (await Achievements()).Select(a => a.Key).ToList();
        Assert.Contains("ring-dip", before);

        var response = await Tap(browser, "pushing", "ring-dip");

        var after = (await Achievements()).Select(a => a.Key).ToList();
        Assert.DoesNotContain("ring-dip", after);
        Assert.DoesNotContain("ring-muscle-up", after);
        Assert.Contains("bar-dip", after);
        var removed = before.Count - after.Count;
        var page = await Get(browser, response.Headers.Location!.OriginalString);
        Assert.Equal(
            removed == 2 ? "Ring dip retiré, avec 1 skill qui en dépend." : $"Ring dip retiré, avec {removed - 1} skills qui en dépendent.",
            page.QuerySelector("[role=status] .alert-title")!.TextContent);
    }

    [Fact]
    public async Task A_tap_changes_only_the_athletes_own_skills()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Lou"));
        await Tap(other, "pulling", "ring-row");
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Tap(browser, "pulling", "box-pull-up");
        await Tap(browser, "pulling", "ring-row");

        var page = await Get(other, "/start/skills/pulling");
        Assert.Equal("Ring row\u00A0: Acquis, 10 reps d'affilée", page.QuerySelector("button[value=ring-row]")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task An_unknown_skill_or_skillset_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/start/skills/swimming")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Tap(browser, "pulling", "flying")).StatusCode);
    }

    private static async Task<HttpResponseMessage> Tap(HttpClient browser, string skillset, string skill) =>
        await browser.Post($"/start/skills/{skillset}", await browser.AntiforgeryToken($"/start/skills/{skillset}"), ("skill", skill));

    private static async Task<DateOnly> Today(HttpClient browser) =>
        DateOnly.Parse((await Get(browser, "/skills/air-squat")).QuerySelector("#date")!.GetAttribute("value")!, System.Globalization.CultureInfo.InvariantCulture);

    private async Task<List<(string Key, int Level, DateOnly On, string? Note)>> Achievements()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var rows = await db.SkillAchievements.IgnoreQueryFilters().Where(a => a.AthleteId == db.Athletes.IgnoreQueryFilters().Single(x => x.Subject == "athlete-a").Id)
            .Select(a => new { a.SkillKey, a.Level, a.AchievedOn, a.Note }).ToListAsync(TestContext.Current.CancellationToken);
        return [.. rows.Select(r => (r.SkillKey, r.Level, r.AchievedOn, r.Note))];
    }

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
