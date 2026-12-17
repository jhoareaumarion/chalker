using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #363: the profile is a menu of settings pages.
public class ProfileMenuTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_profile_holds_no_settings_form_and_each_row_shows_its_value()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();

        // The reset's dialog (#554) and the « Homme / Femme » choice of its own section (#624) are the forms of the
        // profile besides sign-out, outside the menu.
        Assert.Empty(page.QuerySelectorAll("main > .stack-lg form:not([data-signout], [action$='handler=BenchmarkLoads']), main input[type=radio]:not([name=BenchmarkLoads]), main select"));
        Assert.Single(page.QuerySelectorAll("main > dialog form"));
        Assert.Equal(
            [
                ("/profile/run", "Séance", "Compte à rebours 3 s · barre 20 kg · repos 2 min"),
                ("/profile/standards", "Standards par défaut", "Box 60 cm · haltère 12,5 kg · kettlebell 12 kg"),
                ("/profile/target", "Objectif de la semaine", "Aucun"),
                ("/profile/time-zone", "Fuseau horaire", "Europe/Paris"),
            ],
            page.QuerySelectorAll("section[aria-labelledby=h-settings] a.row").Select(a =>
                (a.GetAttribute("href")!, a.QuerySelector(".row-title")!.TextContent, a.QuerySelector(".muted")!.TextContent)));
    }

    [Theory]
    [InlineData("/profile/run", "Séance")]
    [InlineData("/profile/standards", "Standards par défaut")]
    [InlineData("/profile/target", "Objectif de la semaine")]
    [InlineData("/profile/time-zone", "Fuseau horaire")]
    public async Task A_settings_page_has_the_way_back_and_one_save_button(string path, string title)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get(path)).ReadHtml();

        Assert.Equal(title, page.QuerySelector(".back-title h1")!.TextContent);
        Assert.Equal("/profile", page.QuerySelector(".back-title a[aria-label='Retour au profil']")!.GetAttribute("href"));
        Assert.Equal("Enregistrer", Assert.Single(page.QuerySelectorAll("main button[type=submit]")).TextContent.Trim());
        Assert.Equal("page", page.QuerySelector(".mainnav a[href='/profile']")!.GetAttribute("aria-current"));
    }
}
