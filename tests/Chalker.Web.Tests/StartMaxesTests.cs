using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #447, ADR 0044: step 2 of the first arrival, the 1RMs the athlete already knows.
public class StartMaxesTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Step_2_shows_a_tile_per_lift_and_one_date_pre_filled_with_today_in_a_form_with_its_token()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/start/maxes");

        Assert.Equal("Étape 2 sur 2", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Tes maxes", page.QuerySelector("main h1")!.TextContent);
        var tiles = page.QuerySelectorAll("ul.picks .level-tile").ToList();
        Assert.Equal(["Back squat", "Front squat", "Deadlift", "Strict press", "Clean", "Snatch"], tiles.Select(t => t.QuerySelector("label")!.TextContent));
        Assert.All(tiles, t =>
        {
            Assert.NotNull(t.QuerySelector("svg.lift-picto"));
            Assert.Equal("kg", t.QuerySelector(".unit")!.TextContent);
            Assert.Equal(t.QuerySelector("label")!.GetAttribute("for"), t.QuerySelector("input")!.Id);
        });
        var date = page.QuerySelector("#date")!;
        Assert.Equal("Date approximative", page.QuerySelector("label[for=date]")!.TextContent);
        Assert.Equal(date.GetAttribute("max"), date.GetAttribute("value"));
        var form = page.QuerySelector("main form")!;
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("/start/done", page.QuerySelector(".actionbar a.btn-ghost")!.GetAttribute("href"));
    }

    // #512: "Précédent" leads back to step 1, which shows the skills as they were left.
    [Fact]
    public async Task Step_2_has_a_previous_button_to_step_1_which_keeps_the_declared_skills_and_nothing_typed_is_saved()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/start/skills/pulling", await browser.AntiforgeryToken("/start/skills/pulling"), ("skill", "bar-muscle-up"));

        var step2 = await Get(browser, "/start/maxes");

        var previous = step2.QuerySelector("main .title-row a.btn")!;
        Assert.Equal("Précédent", previous.TextContent.Trim());
        Assert.Equal("/start/skills", previous.GetAttribute("href"));
        var step1 = await Get(browser, previous.GetAttribute("href")!);
        Assert.Contains("bar-muscle-up", step1.QuerySelector("main form.tree-fit")!.InnerHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_partial_form_records_one_1RM_per_filled_field_at_the_date_and_the_prs_follow()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("back-squat", "120"), ("deadlift", "150,5"), ("front-squat", " "));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/start/done?on=2026-03-04", response.Headers.Location!.OriginalString);
        var records = await Records();
        Assert.Equal([("Back squat", 1, 120m, new DateOnly(2026, 3, 4)), ("Deadlift", 1, 150.5m, new DateOnly(2026, 3, 4))], records);
        var board = await Get(browser, "/prs");
        Assert.Contains("120", board.QuerySelector("main")!.TextContent);
        Assert.Contains("150,5", board.QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task An_invalid_value_saves_nothing_and_the_form_comes_back_with_the_values_the_summary_and_the_message()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("back-squat", "120"), ("front-squat", "1OO"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await Records());
        var page = await response.ReadHtml();
        Assert.Equal("120", page.QuerySelector("#back-squat")!.GetAttribute("value"));
        Assert.Equal("1OO", page.QuerySelector("#front-squat")!.GetAttribute("value"));
        Assert.Equal("2026-03-04", page.QuerySelector("#date")!.GetAttribute("value"));
        Assert.Equal("Tes maxes n'ont pas été enregistrés : 1 point à corriger", page.QuerySelector(".error-summary .alert-title")!.TextContent);
        Assert.Equal("#front-squat", page.QuerySelector(".error-summary a")!.GetAttribute("href"));
        Assert.Equal("La charge doit être un nombre, par exemple 97,5.", page.QuerySelector("#front-squat-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("#front-squat")!.GetAttribute("aria-invalid"));
        Assert.NotNull(page.QuerySelector(".level-tile.is-invalid #front-squat"));
        Assert.Null(page.QuerySelector("#back-squat-err"));
        Assert.NotNull(page.QuerySelector("main form input[name=__RequestVerificationToken]"));
    }

    [Fact]
    public async Task A_date_after_today_saves_nothing_and_is_reported_once()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2999-01-01", ("back-squat", "120"), ("deadlift", "150"));

        Assert.Empty(await Records());
        var page = await response.ReadHtml();
        Assert.Equal(1, page.QuerySelectorAll("#date-err").Length);
        Assert.StartsWith("La date ne peut pas être dans le futur.", page.QuerySelector("#date-err")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("#date", page.QuerySelector(".error-summary a")!.GetAttribute("href"));
        Assert.Equal("120", page.QuerySelector("#back-squat")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Terminer_with_nothing_filled_leads_to_the_recap_without_a_date_and_saves_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("back-squat", ""));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/start/done", response.Headers.Location!.OriginalString);
        Assert.Empty(await Records());
    }

    private static async Task<HttpResponseMessage> Submit(HttpClient browser, string date, params (string Name, string Value)[] loads) =>
        await browser.Post("/start/maxes", await browser.AntiforgeryToken("/start/maxes"), [.. loads, ("Date", date)]);

    private async Task<List<(string Lift, int Reps, decimal Load, DateOnly On)>> Records()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var rows = await db.RepMaxRecords.IgnoreQueryFilters().Where(r => r.AthleteId == db.Athletes.IgnoreQueryFilters().Single(x => x.Subject == "athlete-a").Id)
            .Join(db.Movements.IgnoreQueryFilters(), r => r.MovementId, m => m.Id, (r, m) => new { m.Name, r.Reps, r.LoadKg, r.PerformedOn })
            .OrderBy(r => r.Name).ToListAsync(TestContext.Current.CancellationToken);
        return [.. rows.Select(r => (r.Name, (int)r.Reps, r.LoadKg, r.PerformedOn))];
    }

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
