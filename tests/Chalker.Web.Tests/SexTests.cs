using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #707, ADR 0047: « Sexe », « Homme » or « Femme », a profile field asked in the first step of the onboarding and in Profil.
public class SexTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Profil_offers_the_choice_in_its_own_section_with_nothing_checked_until_chosen()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/profile")).ReadHtml();

        var section = page.QuerySelector("section[aria-labelledby=h-sex]")!;
        Assert.Equal("Sexe", section.QuerySelector("h2")!.TextContent);
        Assert.Equal("Sexe", section.QuerySelector("legend.visually-hidden")!.TextContent);
        Assert.Equal(["Homme", "Femme"], section.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Equal("Sert à choisir les charges prescrites des benchmarks.", section.QuerySelector(".hint")!.TextContent);
        Assert.Empty(section.QuerySelectorAll("input:checked"));
        // #707: no « Enregistrer » at all, not even without the script: the script saves a choice when it is made.
        Assert.Empty(page.QuerySelectorAll("form[data-sex-save] button"));
        Assert.DoesNotContain("Enregistrer", section.TextContent);
        Assert.True(page.QuerySelector("#h-settings")!.CompareDocumentPosition(section).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
    }

    [Fact]
    public async Task The_choice_is_saved_shown_in_Profil_and_can_be_changed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, "/profile?handler=Sex", "men");

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(Sex.Men, await Stored("athlete-a"));
        Assert.Equal("men", await Checked(browser));
        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal("Choix enregistré.", page.QuerySelector("[role=status]")!.TextContent.Trim());

        await Post(browser, "/profile?handler=Sex", "women");

        Assert.Equal(Sex.Women, await Stored("athlete-a"));
        Assert.Equal("women", await Checked(browser));
    }

    [Fact]
    public async Task Another_athlete_does_not_see_the_choice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("loads-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("loads-b", "B"));

        await Post(browser, "/profile?handler=Sex", "women");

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
        await Post(browser, "/profile?handler=Sex", "men");

        var refused = await Post(browser, "/profile?handler=Sex", value);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(Sex.Men, await Stored("athlete-a"));
    }

    [Fact]
    public async Task The_maxes_step_no_longer_asks_it()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/start/maxes")).ReadHtml();

        Assert.Empty(page.QuerySelectorAll("main .seg, main input[name=Sex]"));
        Assert.Equal("Étape 3 sur 3", page.QuerySelector("main .eyebrow")!.TextContent);
    }

    [Fact]
    public async Task The_first_step_asks_only_the_sex_with_nothing_preselected()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/start/profile")).ReadHtml();

        var form = page.QuerySelector("main form")!;
        Assert.Equal("Étape 1 sur 3", form.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Ton profil", form.QuerySelector("h1")!.TextContent);
        Assert.Equal("Sexe", form.QuerySelector("legend")!.TextContent);
        Assert.Equal(["Homme", "Femme"], form.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Equal("Les charges prescrites des benchmarks ne sont pas les mêmes pour les hommes et les femmes. Tu pourras changer ce choix dans Profil.", form.QuerySelector(".hint")!.TextContent);
        Assert.Empty(form.QuerySelectorAll("input:checked"));
        Assert.Empty(form.QuerySelectorAll(".error-msg"));
        Assert.Equal(["Continuer"], form.QuerySelectorAll("button[type=submit]").Select(b => b.TextContent.Trim()));
        Assert.Empty(form.QuerySelectorAll("a"));
    }

    [Fact]
    public async Task Continuing_without_a_choice_is_refused_by_the_server_and_saves_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/start/profile", await browser.AntiforgeryToken("/start/profile"));
        var page = await response.ReadHtml();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Choisis Homme ou Femme pour continuer.", page.QuerySelector("main .error-msg")!.TextContent.Trim());
        Assert.All(page.QuerySelectorAll(".seg input"), i => Assert.Equal("true", i.GetAttribute("aria-invalid")));
        Assert.Contains("sex-err", page.QuerySelector("fieldset")!.GetAttribute("aria-describedby")!);
        Assert.Null(await Stored("athlete-a"));
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Men")]
    public async Task A_value_other_than_men_or_women_is_refused_in_the_first_step_too(string value)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/start/profile", await browser.AntiforgeryToken("/start/profile"), ("Sex", value));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull((await response.ReadHtml()).QuerySelector("main .error-msg"));
        Assert.Null(await Stored("athlete-a"));
    }

    [Fact]
    public async Task A_choice_in_the_first_step_is_saved_leads_to_the_skills_and_is_shown_selected_when_coming_back()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/start/profile", await browser.AntiforgeryToken("/start/profile"), ("Sex", "women"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/start/skills", response.Headers.Location!.OriginalString);
        Assert.Equal(Sex.Women, await Stored("athlete-a"));
        var skills = await (await browser.Get("/start/skills")).ReadHtml();
        Assert.Equal("Étape 2 sur 3", skills.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("/start/profile", skills.QuerySelector("main .title-row a")!.GetAttribute("href"));
        var back = await (await browser.Get("/start/profile")).ReadHtml();
        Assert.Equal("women", back.QuerySelector(".seg input:checked")!.GetAttribute("value"));
        Assert.Equal("women", await Checked(browser));
    }

    [Fact]
    public async Task The_welcome_page_opens_the_first_step_and_says_three()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/start")).ReadHtml();

        Assert.Equal("/start/profile", page.QuerySelector("main a.btn-primary")!.GetAttribute("href"));
        Assert.Contains("Trois étapes rapides", page.QuerySelector("main p")!.TextContent);
    }

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, string value) =>
        await browser.Post(path, await browser.AntiforgeryToken("/profile"), ("Sex", value));

    private static async Task<string?> Checked(HttpClient browser) =>
        (await (await browser.Get("/profile")).ReadHtml()).QuerySelector("#h-sex + form input:checked")?.GetAttribute("value");

    private async Task<Sex?> Stored(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Athletes.AsNoTracking().Where(a => a.Subject == subject).Select(a => a.Sex).SingleOrDefaultAsync(TestContext.Current.CancellationToken);
    }
}
