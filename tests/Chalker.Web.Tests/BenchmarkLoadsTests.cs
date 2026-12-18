using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #624, ADR 0047: « Homme » or « Femme » for the loads prescribed by the benchmarks, in Profil and in the onboarding.
public class BenchmarkLoadsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Profil_offers_the_choice_in_its_own_section_with_nothing_checked_until_chosen()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/profile")).ReadHtml();

        var section = page.QuerySelector("section[aria-labelledby=h-benchmarks]")!;
        Assert.Equal("Benchmarks", section.QuerySelector("h2")!.TextContent);
        Assert.Equal("Charges des benchmarks", section.QuerySelector("legend")!.TextContent);
        Assert.Equal(["Homme", "Femme"], section.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Equal("Sert seulement aux charges prescrites des benchmarks : celles des hommes ou celles des femmes.", section.QuerySelector(".hint")!.TextContent);
        Assert.Empty(section.QuerySelectorAll("input:checked"));
        // #677: the page keeps « Enregistrer », which saves without the script; the script hides it.
        Assert.Equal("Enregistrer", section.QuerySelector("form[data-benchmark-loads-save] button[type=submit]")!.TextContent.Trim());
        Assert.True(page.QuerySelector("#h-settings")!.CompareDocumentPosition(section).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
    }

    [Fact]
    public async Task The_choice_is_saved_shown_in_Profil_and_can_be_changed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, "/profile?handler=BenchmarkLoads", "men");

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(BenchmarkLoads.Men, await Stored("athlete-a"));
        Assert.Equal("men", await Checked(browser));
        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal("Choix enregistré.", page.QuerySelector("[role=status]")!.TextContent.Trim());

        await Post(browser, "/profile?handler=BenchmarkLoads", "women");

        Assert.Equal(BenchmarkLoads.Women, await Stored("athlete-a"));
        Assert.Equal("women", await Checked(browser));
    }

    [Fact]
    public async Task Another_athlete_does_not_see_the_choice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("loads-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("loads-b", "B"));

        await Post(browser, "/profile?handler=BenchmarkLoads", "women");

        Assert.Equal("women", await Checked(browser));
        Assert.Null(await Checked(other));
        Assert.Null(await Stored("loads-b"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("other")]
    [InlineData("Men")]
    public async Task A_value_other_than_men_or_women_is_refused_and_nothing_changes(string value)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Post(browser, "/profile?handler=BenchmarkLoads", "men");

        var refused = await Post(browser, "/profile?handler=BenchmarkLoads", value);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(BenchmarkLoads.Men, await Stored("athlete-a"));
    }

    [Fact]
    public async Task The_maxes_step_asks_the_same_question_after_the_date_and_before_the_buttons()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/start/maxes")).ReadHtml();

        var form = page.QuerySelector("main form")!;
        Assert.Equal(["Homme", "Femme"], form.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Empty(form.QuerySelectorAll(".seg input:checked"));
        var position = form.QuerySelector(".seg")!.CompareDocumentPosition(form.QuerySelector(".actionbar")!);
        Assert.True(form.QuerySelector("#date")!.CompareDocumentPosition(form.QuerySelector(".seg")!).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
        Assert.True(position.HasFlag(AngleSharp.Dom.DocumentPositions.Following));
    }

    [Fact]
    public async Task The_choice_made_in_the_onboarding_is_saved_with_the_maxes_and_shown_in_Profil()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, ("back-squat", "120"), ("BenchmarkLoads", "women"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(BenchmarkLoads.Women, await Stored("athlete-a"));
        Assert.Equal("women", await Checked(browser));
    }

    [Fact]
    public async Task The_choice_is_saved_even_when_no_max_is_filled()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Submit(browser, ("BenchmarkLoads", "men"));

        Assert.Equal(BenchmarkLoads.Men, await Stored("athlete-a"));
    }

    [Fact]
    public async Task Leaving_it_blank_leaves_it_null_and_skipping_saves_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Submit(browser, ("back-squat", "120"), ("BenchmarkLoads", ""));
        // « Passer cette étape » is a link to the end of the onboarding: nothing is posted.

        Assert.Null(await Stored("athlete-a"));
        Assert.Null(await Checked(browser));
    }

    [Fact]
    public async Task An_invalid_max_saves_nothing_not_even_the_choice_and_the_form_comes_back_with_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, ("back-squat", "1OO"), ("BenchmarkLoads", "men"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await Stored("athlete-a"));
        Assert.Equal("men", (await response.ReadHtml()).QuerySelector(".seg input:checked")!.GetAttribute("value"));
    }

    [Fact]
    public async Task An_invalid_choice_in_the_onboarding_is_refused_and_saves_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Submit(browser, ("back-squat", "120"), ("BenchmarkLoads", "other"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await Stored("athlete-a"));
    }

    [Fact]
    public async Task The_list_of_other_lifts_carries_the_choice_back_to_the_step()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var list = await (await browser.Post("/start/maxes/lifts", await browser.AntiforgeryToken("/start/maxes"), ("BenchmarkLoads", "women"), ("Date", "2026-03-04"), ("toggle", ""))).ReadHtml();
        var carried = list.QuerySelector("input[type=hidden][name=BenchmarkLoads]")!.GetAttribute("value");
        var back = await (await browser.Post("/start/maxes?handler=back", await browser.AntiforgeryToken("/start/maxes"), ("BenchmarkLoads", carried!), ("Date", "2026-03-04"))).ReadHtml();

        Assert.Equal("women", carried);
        Assert.Equal("women", back.QuerySelector(".seg input:checked")!.GetAttribute("value"));
    }

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, string value) =>
        await browser.Post(path, await browser.AntiforgeryToken("/profile"), ("BenchmarkLoads", value));

    private static async Task<HttpResponseMessage> Submit(HttpClient browser, params (string Name, string Value)[] form) =>
        await browser.Post("/start/maxes", await browser.AntiforgeryToken("/start/maxes"), [.. form, ("Date", "2026-03-04")]);

    private static async Task<string?> Checked(HttpClient browser) =>
        (await (await browser.Get("/profile")).ReadHtml()).QuerySelector("#h-benchmarks + form input:checked")?.GetAttribute("value");

    private async Task<BenchmarkLoads?> Stored(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Athletes.AsNoTracking().Where(a => a.Subject == subject).Select(a => a.BenchmarkLoads).SingleOrDefaultAsync(TestContext.Current.CancellationToken);
    }
}
