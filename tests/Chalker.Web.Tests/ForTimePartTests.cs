using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #32: record a For Time workout with my time or my reps at the cap.
public class ForTimePartTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Choosing_for_time_shows_an_optional_cap_the_wod_and_the_result_with_finished_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "for_time"), ("Parts[0].Description", "Fran"), ("Action", "add"))).ReadHtml();

        Assert.Equal("for_time", page.PartTypes().First());
        Assert.Equal("(facultatif)", page.QuerySelector("#partie-1 .if-fortime label[for=p1-cap-min] .optional")!.TextContent);
        Assert.NotNull(page.QuerySelector("input#p1-out-finished[checked]"));
        var capped = page.QuerySelector("input#p1-out-capped")!;
        Assert.Equal("p1-cap-min", capped.GetAttribute("data-requires"));
        Assert.Null(page.QuerySelector("#p1-cap-sec"));
        Assert.Equal("« Cap atteint » est possible seulement avec un time cap.", page.QuerySelector("#p1-out-hint")!.TextContent);
        Assert.NotNull(page.QuerySelector(".if-a input#p1-time-min"));
        Assert.NotNull(page.QuerySelector(".if-b input#p1-missing"));
    }

    [Fact]
    public async Task The_page_loads_the_first_party_script_that_disables_capped_without_a_cap()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/new")).ReadHtml();

        var src = page.QuerySelector("head script[src^='/assets/session-form.js']")!.GetAttribute("src")!;
        var script = await (await browser.Get(src)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("data-requires", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_finished_time_shows_on_the_detail_and_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "15", "finished", "8", "42", ""));

        var part = detail.QuerySelector("main section.card")!;
        Assert.Equal("For Time · cap 15′", part.QuerySelector("h2.part-label")!.TextContent);
        Assert.Equal("21-15-9", part.QuerySelector(".wod-line")!.TextContent);
        Assert.Equal("8:42", detail.QuerySelector("main .score-hero .num")!.TextContent);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal("For Time · cap 15′", line.Closest("li.card")!.QuerySelector("h2 a")!.FirstChild!.TextContent);
        Assert.Equal("8:42", line.Closest("li.card")!.QuerySelector(".score-hero .num")!.TextContent);
    }

    [Fact]
    public async Task Without_a_cap_the_title_is_the_type_alone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "", "finished", "6", "48", ""));

        Assert.Equal("For Time", detail.QuerySelector("main section.card h2.part-label")!.TextContent);
        Assert.Equal("For Time", (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main li.session-fold h2 a")!.FirstChild!.TextContent);
    }

    [Theory]
    [InlineData("15", "Cap + 15 reps manquantes")]
    [InlineData("1", "Cap + 1 rep manquante")]
    public async Task Capped_shows_the_reps_missing_on_the_page_and_the_card(string reps, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "30", "capped", "", "", reps));

        Assert.Equal(score, detail.QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal(score, (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main li.session-fold .score-hero .num")!.TextContent);
    }

    // #749: a draft, the outbox or a page from before the change posts RepsAtCap, the reps done: never read as reps missing.
    [Theory]
    [InlineData("143", "Cap, 143 reps faites")]
    [InlineData("1", "Cap, 1 rep faite")]
    public async Task An_entry_from_before_the_change_keeps_its_reps_done_and_is_corrected_as_such(string reps, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Log(browser, "30", "capped", "", "", reps, "RepsAtCap");
        var detail = await Follow(browser, saved);
        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();

        Assert.Equal(score, detail.QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal("Reps faites au cap", edit.QuerySelector("label[for=p1-capreps]")!.TextContent);
        Assert.Equal(reps, edit.QuerySelector("#p1-capreps")!.GetAttribute("value"));
        Assert.Null(edit.QuerySelector("[name='Parts[0].RepsMissing']"));
    }

    [Theory]
    [InlineData("", "Indique les reps manquantes au cap.")]
    [InlineData("0", "Les reps manquantes sont un nombre entier, 1 ou plus.")]
    public async Task A_cap_needs_at_least_one_rep_missing(string reps, string message)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "15", "capped", "", "", reps)).ReadHtml();

        Assert.Equal("Reps manquantes", page.QuerySelector("label[for=p1-missing]")!.TextContent);
        Assert.Equal(["#p1-missing"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal(message, page.QuerySelector("#p1-missing-err")!.TextContent);
        Assert.Null(page.QuerySelector("[name='Parts[0].RepsAtCap']"));
    }

    [Fact]
    public async Task A_time_over_the_cap_is_refused_with_a_message()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "15", "finished", "18", "42", "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-time-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le temps dépasse le time cap. Corrige le temps ou le cap, ou choisis « Cap atteint ».", page.QuerySelector("#p1-time-err")!.TextContent);
    }

    [Fact]
    public async Task Capped_without_a_cap_is_refused_on_the_cap_field_and_keeps_the_choice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "", "capped", "", "", "50")).ReadHtml();

        Assert.Equal(["#p1-cap-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.NotNull(page.QuerySelector("#p1-cap-err"));
        Assert.NotNull(page.QuerySelector("input#p1-out-capped[checked]"));
        Assert.Equal("50", page.QuerySelector("input#p1-missing")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Values_outside_their_ranges_are_refused_on_their_fields()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "121", "finished", "600", "00", "")).ReadHtml();

        Assert.Equal(["#p1-cap-min", "#p1-time-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le time cap va de 1 à 120 min.", page.QuerySelector("#p1-cap-err")!.TextContent);
        Assert.Equal("Le temps va de 0:01 à 599:59.", page.QuerySelector("#p1-time-err")!.TextContent);
    }

    private static async Task<HttpResponseMessage> Log(HttpClient browser, string capMin, string outcome, string timeMin, string timeSec, string reps, string field = "RepsMissing")
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post(
            "/sessions/new",
            token,
            ("Date", "2026-12-03"),
            ("Parts[0].Type", "for_time"),
            ("Parts[0].CapMin", capMin),
            ("Parts[0].Description", "21-15-9"),
            ("Parts[0].Outcome", outcome),
            ("Parts[0].TimeMin", timeMin),
            ("Parts[0].TimeSec", timeSec),
            ($"Parts[0].{field}", reps));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }
}
