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

    // #686: going back to the list of the other lifts asks for its address again, which has no form to show.
    [Fact]
    public async Task The_list_of_other_lifts_opened_with_a_get_leads_to_step_2()
    {
        var response = await (await _app.SignedInBrowser(StubUser.Member())).Get("/start/maxes/lifts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/start/maxes", response.Headers.Location!.OriginalString);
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

    // #513: other lifts of the catalogue, added from a list and carried by the form until "Terminer".
    [Fact]
    public async Task Step_2_has_a_small_button_next_to_the_1RM_label_that_opens_the_list_of_the_other_lifts()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/start/maxes");

        var button = page.QuerySelector("main .title-row button")!;
        Assert.Equal("Ajouter d'autres lifts", button.TextContent.Trim());
        Assert.Equal("/start/maxes/lifts", button.GetAttribute("formaction"));
        Assert.Equal("1RM", page.QuerySelector("main .title-row .label")!.TextContent);
        Assert.Null(page.QuerySelector("main fieldset:not(.field)"));
    }

    [Fact]
    public async Task The_list_has_every_lift_but_the_six_with_a_plus_button_and_a_check_once_added_and_keeps_what_was_typed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var list = await OpenList(browser, ("back-squat", "120"));

        var names = list.QuerySelectorAll(".list .row-title").Select(n => n.TextContent).ToList();
        Assert.Contains("Power clean", names);
        Assert.Contains("Thruster", names);
        Assert.Equal([.. names.Order(StringComparer.OrdinalIgnoreCase)], names);
        Assert.DoesNotContain(names, n => n is "Back squat" or "Front squat" or "Deadlift" or "Strict press" or "Clean" or "Snatch");
        Assert.All(list.QuerySelectorAll(".list button"), b => Assert.Equal("false", b.GetAttribute("aria-pressed")));
        Assert.Equal("aucun ajouté", list.QuerySelector("[role=status]")!.TextContent.Split(", ")[1]);
        Assert.Equal("120", list.QuerySelector("input[type=hidden][name=back-squat]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Adding_a_lift_shows_its_tile_back_in_step_2_with_the_values_typed_and_removing_it_drops_the_tile_and_its_value()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var added = await Toggle(browser, "power-clean", ("back-squat", "120"), ("Date", "2026-03-04"));
        var check = added.QuerySelector("#lift-power-clean button")!;
        Assert.Equal("true", check.GetAttribute("aria-pressed"));
        Assert.Equal("1 ajouté", added.QuerySelector("[role=status]")!.TextContent.Split(", ")[1]);

        var back = await Back(browser, ("back-squat", "120"), ("Date", "2026-03-04"), ("added", "power-clean"), ("extra-power-clean", "85"));
        Assert.Equal("Power clean", back.QuerySelector("fieldset label[for=extra-power-clean]")!.TextContent);
        Assert.Equal("85", back.QuerySelector("#extra-power-clean")!.GetAttribute("value"));
        Assert.Equal("120", back.QuerySelector("#back-squat")!.GetAttribute("value"));
        Assert.Equal("2026-03-04", back.QuerySelector("#date")!.GetAttribute("value"));
        Assert.Equal("power-clean", back.QuerySelector("input[type=hidden][name=added]")!.GetAttribute("value"));
        Assert.Empty(await Records());

        var removed = await Toggle(browser, "power-clean", ("back-squat", "120"), ("Date", "2026-03-04"), ("added", "power-clean"), ("extra-power-clean", "85"));
        Assert.Equal("false", removed.QuerySelector("#lift-power-clean button")!.GetAttribute("aria-pressed"));
        Assert.Null(removed.QuerySelector("input[name=extra-power-clean]"));
        Assert.Equal("120", removed.QuerySelector("input[type=hidden][name=back-squat]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_filled_added_tile_records_a_1RM_at_the_date_and_an_empty_one_creates_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("back-squat", "120"), ("added", "power-clean"), ("added", "thruster"), ("extra-power-clean", "85"), ("extra-thruster", ""));

        Assert.Equal("/start/done?on=2026-03-04", response.Headers.Location!.OriginalString);
        Assert.Equal([("Back squat", 1, 120m, new DateOnly(2026, 3, 4)), ("Power clean", 1, 85m, new DateOnly(2026, 3, 4))], await Records());
    }

    [Fact]
    public async Task An_invalid_added_value_saves_nothing_and_the_form_comes_back_with_the_added_tiles_and_the_values()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("back-squat", "120"), ("added", "thruster"), ("extra-thruster", "7O"));

        Assert.Empty(await Records());
        var page = await response.ReadHtml();
        Assert.Equal("7O", page.QuerySelector("fieldset #extra-thruster")!.GetAttribute("value"));
        Assert.Equal("120", page.QuerySelector("#back-squat")!.GetAttribute("value"));
        Assert.Equal("#extra-thruster", page.QuerySelector(".error-summary a")!.GetAttribute("href"));
        Assert.Equal("La charge doit être un nombre, par exemple 97,5.", page.QuerySelector("#extra-thruster-err")!.TextContent);
        Assert.Equal("thruster", page.QuerySelector("input[type=hidden][name=added]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_lift_that_is_not_in_the_catalogue_or_is_one_of_the_six_is_ignored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, "2026-03-04", ("added", "swimming"), ("added", "snatch"), ("extra-swimming", "50"), ("extra-snatch", "60"));

        Assert.Equal("/start/done", response.Headers.Location!.OriginalString);
        Assert.Empty(await Records());
    }

    private static async Task<AngleSharp.Html.Dom.IHtmlDocument> OpenList(HttpClient browser, params (string Name, string Value)[] form) =>
        await Toggle(browser, "", form);

    private static async Task<AngleSharp.Html.Dom.IHtmlDocument> Toggle(HttpClient browser, string slug, params (string Name, string Value)[] form)
    {
        var response = await browser.Post("/start/maxes/lifts", await browser.AntiforgeryToken("/start/maxes"), [.. form, ("toggle", slug)]);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task<AngleSharp.Html.Dom.IHtmlDocument> Back(HttpClient browser, params (string Name, string Value)[] form)
    {
        var response = await browser.Post("/start/maxes?handler=back", await browser.AntiforgeryToken("/start/maxes"), form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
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
