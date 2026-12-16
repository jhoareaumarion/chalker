using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #33: record an EMOM and whether I held it.
public class EmomPartTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Choosing_emom_shows_60_seconds_by_default_the_count_the_total_the_result_and_an_optional_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "emom"), ("Parts[1].Type", ""), ("Action", "mv-open-1"))).ReadHtml();

        Assert.Equal("emom", page.PartTypes().First());
        Assert.Equal("60", page.QuerySelector("#partie-1 .if-emom input#p1-len")!.GetAttribute("value"));
        // The script writes the total (#283): the server only leaves the output for it.
        Assert.Equal("", page.QuerySelector("output#p1-total")!.TextContent);
        Assert.Equal("p1-len p1-count", page.QuerySelector("output#p1-total")!.GetAttribute("data-total"));
        Assert.Empty(page.QuerySelectorAll("input[name='Parts[0].Result'][checked]"));
        Assert.NotNull(page.QuerySelector(".if-b input#p1-done"));
        Assert.Equal("decimal", page.QuerySelector("input#p1-load")!.GetAttribute("inputmode"));
    }

    [Theory]
    [InlineData("60", "10")]
    [InlineData("90", "8")]
    public async Task The_form_leaves_the_total_duration_to_the_script_and_states_the_range_of_intervals_done(string length, string count)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, length, count, "", "", "")).ReadHtml();

        Assert.Equal("", page.QuerySelector("output#p1-total")!.TextContent);
        Assert.Equal($"De 0 à {int.Parse(count, System.Globalization.CultureInfo.InvariantCulture) - 1}.", page.QuerySelector("#p1-done-hint")!.TextContent);
    }

    [Theory]
    [InlineData("all", "", "", "Tenu", "EMOM 10′")]
    [InlineData("all", "", "60", "Tenu @ 60 kg", "EMOM 10′")]
    [InlineData("failed", "6", "62,5", "6/10 intervalles @ 62,5 kg", "EMOM 10′")]
    public async Task The_saved_emom_shows_its_score_on_the_detail_and_the_list(string result, string done, string load, string score, string tag)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "60", "10", result, done, load));

        var part = detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal(tag, part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal(score, part.QuerySelector(".score")!.TextContent);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal(tag, line.Closest("li.card")!.QuerySelector("summary h2")!.FirstChild!.TextContent);
        Assert.Equal(score, line.Closest("li.card")!.QuerySelector(".score-hero .num")!.TextContent);
    }

    [Fact]
    public async Task The_card_shows_the_intervals_the_total_and_the_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "90", "8", "all", "", "40"));

        var part = detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal("EMOM 12′", part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal("8 × 90 s", part.QuerySelector("p.muted")!.TextContent);
        Assert.Equal("Tenu @ 40 kg", part.QuerySelector(".score")!.TextContent);
    }

    [Fact]
    public async Task One_failed_interval_uses_the_singular()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "60", "1", "failed", "0", ""));

        Assert.Equal("0/1 intervalle", detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) .score")!.TextContent);
    }

    [Fact]
    public async Task Values_outside_their_ranges_are_refused_on_their_fields()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "5", "10", "failed", "10", "501");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-len", "#p1-done", "#p1-load"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("La durée d'un intervalle est un nombre entier de secondes, de 10 à 600.", page.QuerySelector("#p1-len-err")!.TextContent);
        Assert.Equal("La charge doit être supérieure à 0 et ne pas dépasser 500 kg.", page.QuerySelector("#p1-load-err")!.TextContent);
        Assert.NotNull(page.QuerySelector("input#p1-res-failed[checked]"));
    }

    // #490: an EMOM in max reps, scored by its total of reps.
    [Fact]
    public async Task The_form_offers_an_optional_total_of_reps_after_the_result()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "emom"), ("Parts[1].Type", ""), ("Action", "mv-open-1"))).ReadHtml();

        var input = page.QuerySelector("#partie-1 .if-emom input#p1-totalreps")!;
        Assert.Equal(("Parts[0].TotalReps", "numeric", "5"), (input.GetAttribute("name"), input.GetAttribute("inputmode"), input.GetAttribute("maxlength")));
        Assert.Equal("Total de reps (facultatif)", page.QuerySelector("label[for='p1-totalreps']")!.TextContent);
        Assert.Equal("Pour un EMOM en max reps : le total de toutes les minutes. De 1 à 99\u00a0999.", page.QuerySelector("#p1-totalreps-hint")!.TextContent);
        // It comes after the result, which stays as it was.
        Assert.True(page.QuerySelector("#p1-res-all")!.CompareDocumentPosition(input).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
    }

    [Theory]
    [InlineData("all", "", "", "Tenu · 399 reps")]
    [InlineData("failed", "6", "", "6/10 intervalles · 399 reps")]
    [InlineData("all", "", "12", "Tenu · 399 reps @ 12 kg")]
    public async Task A_total_of_reps_is_saved_with_either_result_and_shown_after_it(string result, string done, string load, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "60", "10", result, done, load, "399"));

        Assert.Equal(score, detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) .score")!.TextContent);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal(score, line.Closest("li.card")!.QuerySelector(".score-hero .num")!.TextContent);
    }

    [Fact]
    public async Task The_total_is_shown_on_the_edit_form_and_left_out_of_a_copy()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Log(browser, "60", "15", "all", "", "", "399");
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();
        Assert.Equal("399", edit.QuerySelector("#p1-totalreps")!.GetAttribute("value"));

        // A copy is to be done again: like the result, the total is not carried (#402).
        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();
        Assert.Null(copy.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.Equal("15", copy.QuerySelector("#p1-count")!.GetAttribute("value"));
    }

    [Theory]
    [InlineData("399,5")]
    [InlineData("0")]
    [InlineData("beaucoup")]
    public async Task A_total_that_is_not_a_whole_number_from_1_to_99999_is_refused_on_its_field(string total)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "60", "15", "all", "", "", total);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        var link = Assert.Single(page.QuerySelectorAll(".error-summary a"));
        Assert.Equal(("#p1-totalreps", "Partie 1 : le total de reps doit être un nombre entier entre 1 et 99\u00a0999"), (link.GetAttribute("href"), link.TextContent));
        Assert.Equal("Un nombre entier, de 1 à 99\u00a0999. Laisse vide si tu n'as pas compté.", page.QuerySelector("#p1-totalreps-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("#p1-totalreps")!.GetAttribute("aria-invalid"));
        Assert.Equal(total, page.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
    }

    private static async Task<HttpResponseMessage> Log(HttpClient browser, string length, string count, string result, string done, string load, string total = "")
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post(
            "/sessions/new",
            token,
            ("Date", "2026-12-03"),
            ("Parts[0].Type", "emom"),
            ("Parts[0].IntervalSeconds", length),
            ("Parts[0].IntervalCount", count),
            ("Parts[0].Description", "3 power cleans"),
            ("Parts[0].Result", result),
            ("Parts[0].IntervalsCompleted", done),
            ("Parts[0].Load", load),
            ("Parts[0].TotalReps", total));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }
}
