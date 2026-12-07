using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #31: record an AMRAP with my rounds and reps.
public class AmrapPartTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Choosing_amrap_shows_duration_wod_and_score_fields_and_keeps_what_was_typed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var response = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Notes", "Bien"), ("Parts[0].Type", "amrap"), ("Parts[0].Description", "10 pull-ups"), ("Action", "add"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Null(page.QuerySelector(".error-summary"));
        Assert.Equal("amrap", page.PartTypes().First());
        Assert.NotNull(page.QuerySelector("#partie-1 .if-amrap input#p1-dur-min"));
        Assert.Null(page.QuerySelector("#p1-dur-sec"));
        Assert.Equal("min", page.QuerySelector("#partie-1 .if-amrap input#p1-dur-min + .unit")!.TextContent);
        Assert.Equal("De 1 à 120 min.", page.QuerySelector("#p1-dur-hint")!.TextContent);
        Assert.Equal("0", page.QuerySelector("#partie-1 .if-amrap input#p1-rounds")!.GetAttribute("value"));
        Assert.Equal("0", page.QuerySelector("#partie-1 .if-amrap input#p1-reps")!.GetAttribute("value"));
        Assert.Equal("WOD", page.QuerySelector("label[for=p1-desc] .if-scored")!.TextContent);
        Assert.Equal("10 pull-ups", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Equal("Bien", page.QuerySelector("textarea#notes")!.TextContent);
        Assert.Equal(0, await SessionCount());
    }

    [Theory]
    [InlineData("5", "12", "5+12")]
    [InlineData("0", "87", "87 reps")]
    [InlineData("0", "1", "1 rep")]
    public async Task The_saved_amrap_shows_type_duration_wod_and_score_on_the_detail_and_the_list(string rounds, string reps, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "12", rounds, reps, "10 pull-ups\r\n15 push-ups");

        var detail = await Follow(browser, response);
        var part = detail.QuerySelector("main .part-view")!;
        Assert.Equal("AMRAP", part.QuerySelector("h2 .tag-type")!.TextContent);
        Assert.Equal(["Durée"], part.QuerySelectorAll(".dl dt").Select(d => d.TextContent));
        Assert.Equal(["12:00"], part.QuerySelectorAll(".dl dd").Select(d => d.TextContent));
        Assert.Equal("10 pull-ups\n15 push-ups", part.QuerySelector(".wod-text")!.TextContent);
        Assert.Equal(score, part.QuerySelector(".score")!.TextContent);

        var list = await (await browser.Get("/sessions")).ReadHtml();
        var line = Assert.Single(list.QuerySelectorAll("main .session-fold-lines li"));
        Assert.Equal("AMRAP 12′", line.QuerySelector(".session-fold-part")!.TextContent);
        Assert.Equal(score, line.QuerySelector(".parts-summary-score")!.TextContent);
    }

    // #101: − and + around the count, from 1 to 10; the saved count shows before the type.
    [Fact]
    public async Task The_count_steps_between_1_and_10_and_shows_before_the_type()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var fresh = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Action", "add"))).ReadHtml();
        Assert.Equal("1", fresh.QuerySelector("#p1-times")!.GetAttribute("value"));
        Assert.True(fresh.QuerySelector("button[value='less-1']")!.HasAttribute("disabled"));

        var up = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].Times", "1"), ("Action", "more-1"))).ReadHtml();
        Assert.Equal("2", up.QuerySelector("#p1-times")!.GetAttribute("value"));
        var top = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].Times", "10"), ("Action", "more-1"))).ReadHtml();
        Assert.Equal("10", top.QuerySelector("#p1-times")!.GetAttribute("value"));
        Assert.True(top.QuerySelector("button[value='more-1']")!.HasAttribute("disabled"));

        var refused = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].Times", "11"), ("Parts[0].DurationMin", "12"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "5"))).ReadHtml();
        Assert.Equal("Le nombre de fois va de 1 à 10.", refused.QuerySelector("#p1-times-err")!.TextContent);

        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].Times", "2"), ("Parts[0].DurationMin", "12"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "5"));
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal("2× AMRAP 12′", list.QuerySelector("main .session-fold-lines .session-fold-part")!.TextContent);
        var edit = await (await browser.Get($"{saved.Headers.Location!.OriginalString}/edit")).ReadHtml();
        Assert.Equal("2", edit.QuerySelector("#p1-times")!.GetAttribute("value"));
    }

    // #96: Renfo has a count, text, load and no score; the list shows "3× Renfo" and its load.
    [Fact]
    public async Task A_renfo_part_is_saved_without_a_score_and_listed_with_its_count_and_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "accessory"), ("Parts[0].Times", "3"), ("Parts[0].Description", "12 curls\n15 dips"), ("Parts[0].Load", "12,5"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var line = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main .session-fold-lines li")!;
        Assert.Equal("3× Renfo – 12 curls, 15 dips – 12,5 kg", line.TextContent);
        var detail = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal("3× Renfo", detail.QuerySelector("main .part-view h2 .tag-type")!.TextContent);
        var edit = await (await browser.Get($"{saved.Headers.Location!.OriginalString}/edit")).ReadHtml();
        Assert.True(edit.QuerySelector("#p1-t-accessory")!.HasAttribute("checked"));
        Assert.Equal("12,5", edit.QuerySelector("#p1-load")!.GetAttribute("value"));
    }

    // #94: a load for the whole WOD, as on the EMOM.
    [Theory]
    [InlineData("amrap", "5+12 @ 40 kg")]
    [InlineData("for_time", "8:42 @ 40 kg")]
    [InlineData("capped", "Cap + 143 reps @ 40 kg")]
    public async Task A_whole_wod_load_follows_the_score_on_the_detail_and_the_list(string kind, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        (string, string)[] fields = kind switch
        {
            "amrap" => [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "12")],
            "for_time" => [("Parts[0].Type", "for_time"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "42")],
            _ => [("Parts[0].Type", "for_time"), ("Parts[0].CapMin", "15"), ("Parts[0].Outcome", "capped"), ("Parts[0].RepsAtCap", "143")],
        };

        var response = await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), ("Parts[0].Description", "x"), ("Parts[0].Load", "40"), .. fields]);

        var detail = await Follow(browser, response);
        Assert.Equal(score, detail.QuerySelector("main .part-view .score")!.TextContent);
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(score, list.QuerySelector("main .parts-summary-score")!.TextContent);
        var edit = await (await browser.Get($"{response.Headers.Location!.OriginalString}/edit")).ReadHtml();
        Assert.Equal("40", edit.QuerySelector("#p1-load")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Invalid_values_are_refused_with_a_message_on_their_field()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, "130", "-2", "1,5", "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-dur-min", "#p1-desc", "#p1-rounds", "#p1-reps"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("La durée va de 1 à 120 min.", page.QuerySelector("#p1-dur-err")!.TextContent);
        Assert.Equal("Les tours complets sont un nombre entier, 0 ou plus.", page.QuerySelector("#p1-rounds-err")!.TextContent);
        Assert.Equal("Les reps en plus sont un nombre entier, 0 ou plus.", page.QuerySelector("#p1-reps-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("input#p1-rounds")!.GetAttribute("aria-invalid"));
        Assert.Equal("-2", page.QuerySelector("input#p1-rounds")!.GetAttribute("value"));
        Assert.Equal("À corriger", page.QuerySelector("#partie-1 .tag-error")!.TextContent);
        Assert.Equal(0, await SessionCount());
    }

    [Fact]
    public async Task A_zero_score_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Log(browser, "12", "0", "0", "Run")).ReadHtml();

        Assert.Equal("Indique au moins un tour complet ou une rep.", page.QuerySelector("#p1-rounds-err")!.TextContent);
    }

    private static async Task<HttpResponseMessage> Log(HttpClient browser, string minutes, string rounds, string reps, string description)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post(
            "/sessions/new",
            token,
            ("Date", "2026-12-03"),
            ("Notes", ""),
            ("Parts[0].Type", "amrap"),
            ("Parts[0].DurationMin", minutes),
            ("Parts[0].Description", description),
            ("Parts[0].Rounds", rounds),
            ("Parts[0].ExtraReps", reps));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }

    private async Task<int> SessionCount()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }
}
