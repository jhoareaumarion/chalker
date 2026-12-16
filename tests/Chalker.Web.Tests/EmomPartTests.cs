using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #33, #520: record an EMOM and its result, one number of reps, by default the sum of its sets.
public class EmomPartTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Note = "Ce score n'a pas l'air de correspondre à la somme des mouvements (113 reps). Tu peux l'enregistrer quand même.";

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Choosing_emom_shows_60_seconds_by_default_the_count_the_total_and_one_result_in_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "emom"), ("Parts[1].Type", ""), ("Action", "mv-open-1"))).ReadHtml();

        Assert.Equal("emom", page.PartTypes().First());
        Assert.Equal("60", page.QuerySelector("#partie-1 .if-emom input#p1-len")!.GetAttribute("value"));
        // The script writes the total (#283): the server only leaves the output for it.
        Assert.Equal("", page.QuerySelector("output#p1-total")!.TextContent);
        Assert.Equal("p1-len p1-count", page.QuerySelector("output#p1-total")!.GetAttribute("data-total"));
        var input = page.QuerySelector("#partie-1 .if-emom input#p1-totalreps")!;
        Assert.Equal(("Parts[0].TotalReps", "numeric", "5", "0"), (input.GetAttribute("name"), input.GetAttribute("inputmode"), input.GetAttribute("maxlength"), input.GetAttribute("data-sum")));
        Assert.Equal("Résultat", page.QuerySelector("label[for='p1-totalreps']")!.TextContent);
        Assert.Equal("reps", input.ParentElement!.QuerySelector(".unit")!.TextContent);
        Assert.Null(input.GetAttribute("value"));
        // "Tous tenus / Échec", the intervals held and the separate total of #490 are gone, and so is the part load.
        Assert.Empty(page.QuerySelectorAll("input[name='Parts[0].Result'], input[name='Parts[0].IntervalsCompleted'], #p1-done, #p1-load"));
        Assert.NotNull(page.QuerySelector("#p1-totalreps-info[hidden]"));
    }

    [Theory]
    [InlineData("", "113")]
    [InlineData("2", "226")]
    public async Task The_result_is_pre_filled_with_the_sum_of_the_sets_times_the_count(string times, string sum)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Post(browser, [.. await RowAndBurpees(), ("Parts[0].Times", times), ("Action", "show")])).ReadHtml();

        var input = page.QuerySelector("#p1-totalreps")!;
        Assert.Equal((sum, sum), (input.GetAttribute("value"), input.GetAttribute("data-sum")));
        Assert.NotNull(page.QuerySelector("#p1-totalreps-info[hidden]"));
        Assert.Null(input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task A_result_saved_blank_takes_the_sum_and_shows_as_reps_on_the_detail_and_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Post(browser, [.. Emom("60", "10"), .. await RowAndBurpees()]));

        var part = detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal("EMOM 10′", part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal("113 reps", part.QuerySelector(".score")!.TextContent);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal("113 reps", line.Closest("li.card")!.QuerySelector(".score-hero .num")!.TextContent);
    }

    // ADR 0025: a page or an outbox entry from before #520 still posts the old result and the part load.
    [Theory]
    [InlineData("all", "")]
    [InlineData("failed", "6")]
    [InlineData("failed", "")]
    public async Task The_old_result_fields_are_accepted_and_ignored(string result, string done)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, [.. Emom("60", "10"), ("Parts[0].Result", result), ("Parts[0].IntervalsCompleted", done), ("Parts[0].Load", "40"), ("Parts[0].TotalReps", "399")]);

        var detail = await Follow(browser, saved);
        Assert.Equal("399 reps", detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) .score")!.TextContent);
        // Until #523, every interval is written as held, so that the previous release reads it after a rollback.
        await using var scope = _app.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQuery<string>($"select intervals_completed || '/' || interval_count || ' ' || coalesce(load_kg::text, 'null') as \"Value\" from session_parts")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("10/10 null", stored);
    }

    [Fact]
    public async Task One_rep_uses_the_singular()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Post(browser, [.. Emom("60", "1"), ("Parts[0].TotalReps", "1")]));

        Assert.Equal("1 rep", detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) .score")!.TextContent);
    }

    [Fact]
    public async Task A_result_that_differs_from_the_sum_is_saved_and_the_note_says_so_on_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, [.. Emom("60", "10"), .. await RowAndBurpees(), ("Parts[0].TotalReps", "120")]);

        var detail = await Follow(browser, saved);
        Assert.Equal("120 reps", detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) .score")!.TextContent);
        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();
        var input = edit.QuerySelector("#p1-totalreps")!;
        Assert.Equal(("120", "113", "p1-totalreps-info"), (input.GetAttribute("value"), input.GetAttribute("data-sum"), input.GetAttribute("aria-describedby")));
        var note = edit.QuerySelector("#p1-totalreps-info")!;
        Assert.False(note.HasAttribute("hidden"));
        Assert.Equal(Note, note.TextContent.Trim());
        Assert.Contains("score-info", note.ClassList);
        Assert.Equal("Ce score n'a pas l'air de correspondre à la somme des mouvements ({0} reps). Tu peux l'enregistrer quand même.", note.GetAttribute("data-note-other"));
    }

    [Fact]
    public async Task The_card_shows_the_intervals()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var detail = await Follow(browser, await Post(browser, [.. Emom("90", "8"), ("Parts[0].TotalReps", "80")]));

        var part = detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal("EMOM 12′", part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal("8 × 90 s", part.QuerySelector("p.muted")!.TextContent);
    }

    [Fact]
    public async Task A_blank_result_is_required_when_the_sets_add_up_to_0()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Post(browser, Emom("60", "10"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        var link = Assert.Single(page.QuerySelectorAll(".error-summary a"));
        Assert.Equal(("#p1-totalreps", "Partie 1 : Indique ton résultat, en reps."), (link.GetAttribute("href"), link.TextContent));
        Assert.Equal("Indique ton résultat, en reps.", page.QuerySelector("#p1-totalreps-err")!.TextContent);
        Assert.Equal("p1-totalreps-err", page.QuerySelector("#p1-totalreps")!.GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task Values_outside_their_ranges_are_refused_on_their_fields()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Post(browser, [.. Emom("5", "10"), ("Parts[0].TotalReps", "100000")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-len", "#p1-totalreps"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("La durée d'un intervalle est un nombre entier de secondes, de 10 à 600.", page.QuerySelector("#p1-len-err")!.TextContent);
        Assert.Equal("Partie 1 : le résultat doit être un nombre entier entre 1 et 99 999", page.QuerySelectorAll(".error-summary a")[1].TextContent);
    }

    [Theory]
    [InlineData("399,5")]
    [InlineData("0")]
    [InlineData("beaucoup")]
    public async Task A_result_that_is_not_a_whole_number_from_1_to_99999_is_refused_on_its_field(string total)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Post(browser, [.. Emom("60", "15"), ("Parts[0].TotalReps", total)]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Le résultat est un nombre entier de reps, de 1 à 99 999.", page.QuerySelector("#p1-totalreps-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("#p1-totalreps")!.GetAttribute("aria-invalid"));
        Assert.Equal(total, page.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
    }

    [Fact]
    public async Task The_result_is_shown_on_the_edit_form_and_a_copy_starts_from_the_sum()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Post(browser, [.. Emom("60", "15"), .. await RowAndBurpees(), ("Parts[0].TotalReps", "399")]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();
        Assert.Equal("399", edit.QuerySelector("#p1-totalreps")!.GetAttribute("value"));

        // A copy is to be done again (#402): the result is not carried, the form starts from the sum of the sets.
        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();
        Assert.Equal("113", copy.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.NotNull(copy.QuerySelector("#p1-totalreps-info[hidden]"));
        Assert.Equal("15", copy.QuerySelector("#p1-count")!.GetAttribute("value"));
    }

    private static (string, string)[] Emom(string length, string count) =>
        [("Parts[0].IntervalSeconds", length), ("Parts[0].IntervalCount", count), ("Parts[0].Description", "Row et burpees")];

    private static readonly string[] RowCalories = ["13", "13", "12", "12"];
    private static readonly string[] BurpeeReps = ["10", "10", "9", "9"];

    // The mockup's EMOM: Row 14, 13, 13, 12, 12 cal and Burpee 11, 10, 10, 9, 9 reps: 64 cal + 49 reps = 113.
    private async Task<(string, string)[]> RowAndBurpees() =>
    [
        ("Parts[0].Movements[0]", await Id("row erg")), ("Parts[0].Reps[0]", ""),
        ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cal"), ("Parts[0].Qty[0].Value", "14"),
        .. RowCalories.SelectMany((value, i) => new[] { ($"Parts[0].MoreSets[{i}].Line", "0"), ($"Parts[0].MoreSets[{i}].Unit", "cal"), ($"Parts[0].MoreSets[{i}].Value", value) }),
        ("Parts[0].Movements[1]", await Id("burpee")), ("Parts[0].Reps[1]", "11"),
        .. BurpeeReps.SelectMany((reps, i) => new[] { ($"Parts[0].MoreSets[{i + 4}].Line", "1"), ($"Parts[0].MoreSets[{i + 4}].Reps", reps) }),
    ];

    private static async Task<HttpResponseMessage> Post(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), ("Parts[0].Type", "emom"), .. fields]);
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
