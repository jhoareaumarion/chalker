using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #747, ADR 0053: a rest between two parts is shown at its place, kept by the session form, and counts in no figure.
public sealed class RestPartTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly (string, string)[] Mobility = [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Mobilité")];
    private static readonly (string, string)[] Run = [("Parts[2].Type", "free_form"), ("Parts[2].Description", "Course")];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_card_and_the_page_say_it_at_its_place_and_the_title_leaves_it_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", "2:00");

        Assert.Equal("free_form, rest 120, free_form", await Stored());
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal("Libre + Libre", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal(["Libre", "Repos 2:00", "Libre"], page.QuerySelectorAll("main section.card:not(#effort) .part-kind").Select(p => p.TextContent.Trim()));
        var rest = page.QuerySelector("main section[aria-label='Repos 2:00']")!;
        Assert.Equal("Repos 2:00", rest.TextContent.Trim());
        Assert.Null(page.QuerySelector("main .score-band .score-hero"));

        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(["Libre", "Repos 2:00", "Libre"], list.QuerySelectorAll("li.session-fold .part-kind").Select(p => p.TextContent.Trim()));
        Assert.StartsWith("Libre + Libre,", list.QuerySelector("li.session-fold a.stretched")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_form_shows_corrects_and_copies_a_rest_and_offers_none_to_another_part()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", "2:30");
        var path = Html.EditPath(card);

        var edit = await (await browser.Get(path)).ReadHtml();
        Assert.Equal("2:30", edit.QuerySelector("#p2-rest")!.GetAttribute("value"));
        Assert.True(edit.QuerySelector("#p2-t-rest")!.HasAttribute("checked"));
        Assert.Null(edit.QuerySelector("#p1-t-rest, #p3-t-rest, #p1-rest, #p3-rest"));
        Assert.Null(((IHtmlTemplateElement)edit.QuerySelector("template[data-part-template]")!).Content.QuerySelector(".t-rest, .if-rest"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, Fields(edit))).StatusCode);
        Assert.Equal("free_form, rest 150, free_form", await Stored());

        var again = await (await browser.Get(path)).ReadHtml();
        (string, string)[] With(string rest) => [.. Fields(again).Select(f => f.Item1 == "Parts[1].Rest" ? (f.Item1, rest) : f)];
        var wrong = await (await Post(browser, path, With("31:00"))).ReadHtml();
        Assert.Equal("Le repos va de 0:05 à 30:00.", wrong.QuerySelector("#p2-rest-err")!.TextContent.Trim());
        Assert.Equal(("true", "31:00"), (wrong.QuerySelector("#p2-rest")!.GetAttribute("aria-invalid"), wrong.QuerySelector("#p2-rest")!.GetAttribute("value")));
        Assert.Equal("#p2-rest", wrong.QuerySelector(".error-summary a")!.GetAttribute("href"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, With("3:00"))).StatusCode);
        Assert.Equal("free_form, rest 180, free_form", await Stored());

        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();
        Assert.Equal("3:00", copy.QuerySelector("#p2-rest")!.GetAttribute("value"));
    }

    // Every way in: the steps, the session form, and the correction of a session whose other parts are removed.
    [Fact]
    public async Task A_session_holding_only_a_rest_is_refused_everywhere()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] alone = [("Date", "2026-12-03T18:30"), ("Parts[0].Type", "rest"), ("Parts[0].Rest", "2:00")];

        var steps = await (await Post(browser, "/sessions/new/steps", [.. alone, ("Steps", "{}")])).ReadHtml();
        var said = Assert.Single(steps.QuerySelectorAll("[data-refused] li"));
        Assert.Equal(("add-h", "Ajoute une partie qui n’est pas un repos."), (said.GetAttribute("data-field"), said.TextContent));
        var form = await (await Post(browser, "/sessions/new", alone)).ReadHtml();
        Assert.Equal("Ajoute une partie qui n’est pas un repos.", form.QuerySelector(".error-summary a[href='#add-h']")!.TextContent);
        Assert.Equal("", await Stored());

        var path = Html.EditPath(await Save(browser, "2026-12-03T18:30", "2:00"));
        var edit = await (await browser.Get(path)).ReadHtml();
        var left = Fields(edit).Where(f => !f.Item1.StartsWith("Parts[0]", StringComparison.Ordinal) && !f.Item1.StartsWith("Parts[2]", StringComparison.Ordinal))
            .Select(f => (f.Item1.Replace("Parts[1]", "Parts[0]", StringComparison.Ordinal), f.Item2));
        var refused = await (await Post(browser, path, [.. left])).ReadHtml();
        Assert.Equal("Ajoute une partie qui n’est pas un repos.", refused.QuerySelector(".error-summary a[href='#add-h']")!.TextContent);
        Assert.Equal("free_form, rest 120, free_form", await Stored());
    }

    [Fact]
    public async Task The_run_counts_it_down_between_the_two_parts_and_keeps_it_when_done()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, Soon(), "3:30");
        var run = $"/sessions/{Html.SessionId(card)}/run";

        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal(["Libre A", "Libre B"], page.QuerySelectorAll("li[data-part]").Select(p => p.GetAttribute("data-title")));
        Assert.Equal(["free", "rest", "free"], page.QuerySelectorAll("[data-step]").Select(s => s.GetAttribute("data-kind")));
        var rest = page.QuerySelector("[data-step][data-kind=rest]")!;
        Assert.Equal(("210", "true", "Repos 3:30"), (rest.GetAttribute("data-seconds"), rest.GetAttribute("data-between"), rest.TextContent.Trim()));

        var saved = await Post(browser, run, ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), ("results[0].Step", "0"), ("results[1].Step", "1"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("free_form, rest 210, free_form", await Stored());
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold.planned"));
    }

    // Validating a plan is its correction (ADR 0029): the rest goes through the form.
    [Fact]
    public async Task A_plan_validated_without_the_run_keeps_its_rest()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var path = Html.EditPath(await Save(browser, Soon(), "1:00"));
        var edit = await (await browser.Get(path)).ReadHtml();

        (string, string)[] fields = [.. Fields(edit).Where(f => f.Item1 != "Date"), ("Date", "2026-12-03T18:30")];
        var saved = await Post(browser, path, fields);

        Assert.True(saved.StatusCode is HttpStatusCode.Redirect, await saved.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("free_form, rest 60, free_form", await Stored());
    }

    [Theory]
    [InlineData("rest_seconds = null")]
    [InlineData("rest_seconds = 4")]
    [InlineData("rest_seconds = 1801")]
    [InlineData("times = 2")]
    [InlineData("is_warmup = true")]
    [InlineData("description = 'Run'")]
    [InlineData("type = 'free_form', description = 'Run'")]
    public async Task The_database_refuses_a_rest_that_is_more_or_less_than_its_duration(string change)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "2026-12-03T18:30", "2:00");
        await using var scope = _app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database;
        var sql = $"update session_parts set {change} where type = 'rest'";

        var refused = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));

        Assert.Equal(PostgresErrorCodes.CheckViolation, refused.SqlState);
    }

    private string Soon() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, params (string, string)[] fields) =>
        await browser.Post(path, await browser.AntiforgeryToken(path), fields);

    // As « WOD libre » posts it: a rest between two parts.
    private static async Task<string> Save(HttpClient browser, string date, string rest)
    {
        var saved = await Post(browser, "/sessions/new/steps", [("Date", date), ("Steps", "{}"), .. Mobility, ("Parts[1].Type", "rest"), ("Parts[1].Rest", rest), .. Run]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    private async Task<string> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var parts = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters().OrderBy(p => p.Position).ToListAsync(TestContext.Current.CancellationToken);
        return string.Join(", ", parts.Select(p => p is RestPart rest ? $"rest {rest.RestSeconds}" : "free_form"));
    }

    // What a browser without script posts of the form.
    private static (string, string)[] Fields(IHtmlDocument page) =>
    [
        .. page.QuerySelectorAll("#session-form [name]").Where(f => !f.HasAttribute("disabled") && f.Closest("template, fieldset[disabled]") is null && f.GetAttribute("name") != "__RequestVerificationToken").SelectMany(f => f switch
        {
            IHtmlInputElement { Type: "radio" or "checkbox", IsChecked: false } => [],
            IHtmlInputElement input => [(input.Name!, input.Value ?? "")],
            IHtmlSelectElement select => [(select.Name!, select.Value ?? "")],
            IHtmlTextAreaElement area => [(area.Name!, area.Value ?? "")],
            _ => Array.Empty<(string, string)>(),
        }),
    ];
}
