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

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "for_time"), ("Parts[0].Description", "Fran"), ("Action", "type-1"))).ReadHtml();

        Assert.Equal("For Time", page.QuerySelector("#partie-1 .part-bar .tag-type")!.TextContent);
        Assert.Equal("(facultatif)", page.QuerySelector("#partie-1 fieldset:has(#p1-cap-min) .optional")!.TextContent);
        Assert.NotNull(page.QuerySelector("input#p1-out-finished[checked]"));
        var capped = page.QuerySelector("input#p1-out-capped")!;
        Assert.Equal("p1-cap-min p1-cap-sec", capped.GetAttribute("data-requires"));
        Assert.Equal("« Cap atteint » est possible seulement avec un time cap.", page.QuerySelector("#p1-out-hint")!.TextContent);
        Assert.NotNull(page.QuerySelector(".if-a input#p1-time-min"));
        Assert.NotNull(page.QuerySelector(".if-b input#p1-capreps"));
    }

    [Fact]
    public async Task The_page_loads_the_first_party_script_that_disables_capped_without_a_cap()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/new")).ReadHtml();

        var src = page.QuerySelector("head script[src^='/assets/chalker.js']")!.GetAttribute("src")!;
        var script = await (await browser.Get(src)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("data-requires", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_finished_time_shows_on_the_detail_and_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "15", "00", "finished", "8", "42", ""));

        var part = detail.QuerySelector("main .part-view")!;
        Assert.Equal("For Time", part.QuerySelector("h2 .tag-type")!.TextContent);
        Assert.Equal(["Time cap"], part.QuerySelectorAll(".dl dt").Select(d => d.TextContent));
        Assert.Equal(["15:00"], part.QuerySelectorAll(".dl dd").Select(d => d.TextContent));
        Assert.Equal("21-15-9", part.QuerySelector(".wod-text")!.TextContent);
        Assert.Equal("8:42", part.QuerySelector(".score")!.TextContent);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .parts-summary li"));
        Assert.Equal("For Time · cap 15:00", line.QuerySelector(".tag-type")!.TextContent);
        Assert.Equal("8:42", line.QuerySelector(".parts-summary-score")!.TextContent);
    }

    [Fact]
    public async Task Without_a_cap_there_are_no_facts_and_the_tag_is_the_type_alone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "", "", "finished", "6", "48", ""));

        Assert.Null(detail.QuerySelector("main .part-view .dl"));
        Assert.Equal("For Time", (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main .parts-summary .tag-type")!.TextContent);
    }

    [Theory]
    [InlineData("143", "Cap + 143 reps")]
    [InlineData("1", "Cap + 1 rep")]
    public async Task Capped_shows_the_reps_at_the_cap(string reps, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Log(browser, "30", "00", "capped", "", "", reps));

        Assert.Equal(score, detail.QuerySelector("main .part-view .score")!.TextContent);
    }

    [Fact]
    public async Task A_time_over_the_cap_is_refused_with_a_message()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "15", "00", "finished", "18", "42", "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-time-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le temps dépasse le time cap. Corrige le temps ou le cap, ou choisis « Cap atteint ».", page.QuerySelector("#p1-time-err")!.TextContent);
    }

    [Fact]
    public async Task Capped_without_a_cap_is_refused_on_the_cap_field_and_keeps_the_choice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "", "", "capped", "", "", "50")).ReadHtml();

        Assert.Equal(["#p1-cap-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.NotNull(page.QuerySelector("#p1-cap-err"));
        Assert.NotNull(page.QuerySelector("input#p1-out-capped[checked]"));
        Assert.Equal("50", page.QuerySelector("input#p1-capreps")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Values_outside_their_ranges_are_refused_on_their_fields()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "121", "00", "finished", "600", "00", "")).ReadHtml();

        Assert.Equal(["#p1-cap-min", "#p1-time-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le time cap va de 0:01 à 120:00.", page.QuerySelector("#p1-cap-err")!.TextContent);
        Assert.Equal("Le temps va de 0:01 à 599:59.", page.QuerySelector("#p1-time-err")!.TextContent);
    }

    private static async Task<HttpResponseMessage> Log(HttpClient browser, string capMin, string capSec, string outcome, string timeMin, string timeSec, string repsAtCap)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post(
            "/sessions/new",
            token,
            ("Date", "2026-12-03"),
            ("Parts[0].Type", "for_time"),
            ("Parts[0].CapMin", capMin),
            ("Parts[0].CapSec", capSec),
            ("Parts[0].Description", "21-15-9"),
            ("Parts[0].Outcome", outcome),
            ("Parts[0].TimeMin", timeMin),
            ("Parts[0].TimeSec", timeSec),
            ("Parts[0].RepsAtCap", repsAtCap));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }
}
