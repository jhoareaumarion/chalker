using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #855: the apps catalogue, « Applis et appareils » opened from Profil, through a stub of Open Wearables.
public class AppsCatalogueTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly StubOpenWearables _wearables = new();
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Wearables = _wearables;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
    }

    [Fact]
    public async Task Profil_opens_the_catalogue_from_the_header_of_its_section()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var profile = await Page(browser, "/profile");

        var link = profile.QuerySelector("section[aria-labelledby=h-connections] .section-head > a.btn-icon")!;
        Assert.Equal(("/profile/apps", "Connecter une appli ou un appareil"), (link.GetAttribute("href"), link.GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Tiles_are_connectable_first_then_soon_alphabetically_and_only_Polar_and_Withings_are_links()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/profile/apps");

        Assert.Equal("Applis et appareils", page.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Polar", "Withings", "Garmin Connect", "Google Fit", "Samsung Health", "Strava"], Names(page));
        Assert.Null(page.QuerySelector("[role=status]"));
        // Polar (#862, #884): its logo, what it brings, and that Chalker uses it in a coming version.
        var polar = page.QuerySelectorAll(".app-tile")[0];
        Assert.Equal("/profile/polar/connect", polar.QuerySelector("h3 > a.stretched")!.GetAttribute("href"));
        Assert.Equal("Connecter", polar.QuerySelector(".app-tile-foot")!.TextContent.Trim());
        Assert.Equal("", polar.QuerySelector("img.app-icon")!.GetAttribute("alt"));
        Assert.StartsWith("/assets/polar.png?v=", polar.QuerySelector("img.app-icon")!.GetAttribute("src"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(polar.QuerySelector("img.app-icon")!.GetAttribute("src")!)).StatusCode);
        Assert.Equal("Entraînements, sommeil et cardio. Collectés dès maintenant, utilisés dans une prochaine version de Chalker", polar.QuerySelector("p.muted")!.TextContent);
        var withings = page.QuerySelectorAll(".app-tile")[1];
        Assert.Equal("/profile/withings/connect", withings.QuerySelector("h3 > a.stretched")!.GetAttribute("href"));
        Assert.Equal("Connecter", withings.QuerySelector(".app-tile-foot")!.TextContent.Trim());
        Assert.StartsWith("/assets/withings.png?v=", withings.QuerySelector("img.app-icon")!.GetAttribute("src"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(withings.QuerySelector("img.app-icon")!.GetAttribute("src")!)).StatusCode);

        var soon = page.QuerySelectorAll(".app-tile.is-soon").ToList();
        Assert.Equal(4, soon.Count);
        Dictionary<string, string> logos = new() { ["Garmin Connect"] = "garmin", ["Google Fit"] = "google-fit", ["Samsung Health"] = "samsung-health", ["Strava"] = "strava" };
        Assert.All(soon, tile =>
        {
            Assert.Empty(tile.QuerySelectorAll("a, button, [tabindex]"));
            Assert.Equal("Bientôt", tile.QuerySelector(".app-tile-foot")!.TextContent.Trim());
            var logo = tile.QuerySelector("img.app-icon")!;
            Assert.Equal("", logo.GetAttribute("alt"));
            Assert.StartsWith($"/assets/{logos[tile.QuerySelector("h3")!.TextContent]}.png?v=", logo.GetAttribute("src"), StringComparison.Ordinal);
        });
        foreach (var logo in soon.Select(tile => tile.QuerySelector("img.app-icon")!.GetAttribute("src")!))
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.Get(logo)).StatusCode);
        }
    }

    [Fact]
    public async Task The_search_ignores_case_and_accents_and_says_how_many_tiles_match()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/profile/apps?q=G%C3%94%C3%94GLE");

        Assert.Equal(["Google Fit"], Names(page));
        Assert.Equal("Une appli sur 6 contient «\u00a0GÔÔGLE\u00a0». Effacer la recherche", page.QuerySelector("[role=status]")!.TextContent.Trim());
        Assert.Equal("GÔÔGLE", ((IHtmlInputElement)page.QuerySelector("input[type=search]")!).Value);
        Assert.Equal("/profile/apps", page.QuerySelector("[role=status] a")!.GetAttribute("href"));

        var several = await Page(browser, "/profile/apps?q=g");
        Assert.Equal(["Withings", "Garmin Connect", "Google Fit", "Samsung Health"], Names(several));
        Assert.StartsWith("4 applis sur 6 contiennent «\u00a0g\u00a0».", several.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_no_match_the_page_says_so_and_shows_no_tile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/profile/apps?q=fitbit");

        Assert.Empty(Names(page));
        Assert.Null(page.QuerySelector(".app-tiles"));
        Assert.Equal("Aucune appli ne contient «\u00a0fitbit\u00a0». Effacer la recherche", page.QuerySelector("[role=status]")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_connected_Withings_moves_to_the_end_and_leads_to_Profil()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/profile/withings/connect", await browser.AntiforgeryToken("/profile/withings/connect"));
        var state = _wearables.States.Single();
        var back = await browser.Get($"/profile/withings/return?code=the-code&state={state}");
        Assert.Equal("/profile?withings=connected", back.Headers.Location!.OriginalString);
        _wearables.Connections[_wearables.Users.Single()] = ("active", null);

        var page = await Page(browser, "/profile/apps");

        Assert.Equal(["Polar", "Garmin Connect", "Google Fit", "Samsung Health", "Strava", "Withings"], Names(page));
        var tile = page.QuerySelectorAll(".app-tile")[^1];
        Assert.Equal("Connecté", tile.QuerySelector(".app-tile-foot .tag")!.TextContent.Trim());
        Assert.Equal("Voir dans Profil", tile.QuerySelector("a.stretched")!.TextContent);
        Assert.Equal("/profile", tile.QuerySelector("a.stretched")!.GetAttribute("href"));
        Assert.Null(tile.QuerySelector("h3 a"));
    }

    private static string[] Names(IHtmlDocument page) => [.. page.QuerySelectorAll(".app-tile h3").Select(h => h.TextContent)];

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}

// #855: without Chalker__Wearables__*, the catalogue does not exist, as the Withings pages.
public class AppsCatalogueNotConfiguredTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_catalogue_answers_404()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/profile/apps")).StatusCode);
    }
}
