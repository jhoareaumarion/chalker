using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #944: what Chalker does with the data is readable without signing in.
public class PrivacyPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task An_anonymous_visitor_reads_the_page_without_navigation_or_cookie()
    {
        var response = await _app.CreateBrowser().Get("/privacy");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var page = await response.ReadHtml();
        Assert.Equal("Confidentialité", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("2026-12-26", page.QuerySelector("main time")!.GetAttribute("datetime"));
        Assert.Equal("26 décembre 2026", page.QuerySelector("main time")!.TextContent);
        Assert.Contains("toutes tes pesées passées", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        // What the app reads in the calendar of the phone is said before it reads it (ADR 0072).
        Assert.Contains("lus dans le calendrier Peppy de ton téléphone", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("nav, .back-title, form"));
        var mails = page.QuerySelectorAll("main a[href^='mailto:']");
        Assert.Equal(3, mails.Length);
        Assert.All(mails, a => Assert.Equal("mailto:" + a.TextContent, a.GetAttribute("href")));
        Assert.Equal("https://www.cnil.fr/", page.QuerySelector("main a[href^='http']")!.GetAttribute("href"));
        // Nothing is loaded from another site.
        Assert.All(page.QuerySelectorAll("script[src], link[href], img[src], use[href]"),
            e => Assert.StartsWith("/", e.GetAttribute("src") ?? e.GetAttribute("href"), StringComparison.Ordinal));
    }

    // #1138: an athlete finds the part that concerns them, and what each part says is not said of the other.
    [Fact]
    public async Task The_page_tells_the_app_and_the_site_apart()
    {
        var page = await (await _app.CreateBrowser().Get("/privacy")).ReadHtml();

        var links = page.QuerySelectorAll("section[aria-labelledby='h-which'] a");
        Assert.Equal(["L'appli Android", "Le site"], links.Select(a => a.TextContent));
        var parts = links.Select(a => page.QuerySelector(a.GetAttribute("href")!)!).ToList();
        Assert.Equal(["L'appli Android", "Le site"], parts.Select(s => s.QuerySelector("h2")!.TextContent));
        Assert.Contains("Seule ta clé de récupération l'ouvre", parts[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Il ne les garde pas et ne les écrit dans aucun journal.", parts[0].TextContent, StringComparison.Ordinal);
        // Not in the app: nothing announces them there.
        Assert.DoesNotMatch("(?i)garmin|photo|mistral|open wearables", parts[0].TextContent);
        // #1134: the report of the app has no email address, unlike that of the site.
        Assert.Contains("Ton adresse e-mail n'y est pas.", parts[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("tes données sont enregistrées sur le serveur de Chalker", parts[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("Les sauvegardes chiffrées de ton appli Android sont effacées aussi.", parts[1].TextContent, StringComparison.Ordinal);
    }

    // #1141: what the site deletes after a switch to the app, and what stays, is said before the first deletion.
    [Fact]
    public async Task The_page_says_what_stays_after_the_switch_to_the_app()
    {
        var page = await (await _app.CreateBrowser().Get("/privacy")).ReadHtml();

        Assert.Contains("au plus tôt 30 jours après", page.QuerySelector("#android")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("activer les sauvegardes crée ton compte Chalker", page.QuerySelector("#android")!.TextContent, StringComparison.Ordinal);
        var section = page.QuerySelector("#site section[aria-labelledby='h-switched']")!;
        Assert.Equal("Après ton passage du site à l'appli", section.QuerySelector("h3")!.TextContent);
        Assert.StartsWith("Sont supprimés du site, pour de bon", section.QuerySelector("p")!.TextContent, StringComparison.Ordinal);
        Assert.Collection(section.QuerySelectorAll("li"),
            li => Assert.StartsWith("une ligne à ton nom", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("les sauvegardes chiffrées", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("les mouvements que tu as ajoutés", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("ton compte de connexion", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("ce que Withings, Polar, Garmin", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("d'éventuelles copies", li.TextContent, StringComparison.Ordinal));
        Assert.Contains("14 jours après la suppression", section.TextContent, StringComparison.Ordinal);
    }

    // #990: what Garmin sends, readable before the watch is connected.
    [Fact]
    public async Task The_page_describes_Garmin()
    {
        var page = await (await _app.CreateBrowser().Get("/privacy")).ReadHtml();

        var card = page.QuerySelectorAll("main .card").Single(c => c.QuerySelector("h4")?.TextContent == "Garmin");
        Assert.Collection(card.QuerySelectorAll("li"),
            li => Assert.StartsWith("tes entraînements", li.TextContent, StringComparison.Ordinal),
            li => Assert.StartsWith("tes nuits", li.TextContent, StringComparison.Ordinal),
            li => Assert.Equal("à partir de la connexion seulement, rien d'avant", li.TextContent),
            li => Assert.StartsWith("Open Wearables reçoit et garde aussi", li.TextContent, StringComparison.Ordinal));
        Assert.Collection(card.QuerySelectorAll("p"),
            p => Assert.StartsWith("Sur le site de Garmin, tu peux refuser", p.TextContent, StringComparison.Ordinal),
            p => Assert.Contains("Ni lui ni Chalker ne gardent le tracé.", p.TextContent, StringComparison.Ordinal));
        var text = page.QuerySelector("main")!.TextContent;
        Assert.Contains("Withings, Polar et Garmin n'envoient rien", text, StringComparison.Ordinal);
        Assert.Contains("de Polar ou de Garmin ne se suppriment pas un par un", text, StringComparison.Ordinal);
        Assert.Contains("de Polar et de Garmin.", text, StringComparison.Ordinal);
        Assert.Contains("vérifie dans ton compte Garmin Connect", text, StringComparison.Ordinal);
        Assert.Contains("ce que Withings, Polar, Garmin et les autres services", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_athlete_keeps_the_navigation_and_gets_the_way_back_to_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/privacy")).ReadHtml();

        Assert.NotNull(page.QuerySelector("nav.mainnav a[href='/profile'][aria-current='page']"));
        Assert.NotNull(page.QuerySelector(".back-title a[href='/profile']"));
    }

    [Fact]
    public async Task Someone_signed_in_without_access_reads_it_without_navigation()
    {
        var browser = _app.CreateBrowser();
        await _app.SignIn(browser, new StubUser("stranger", "Stranger", "stranger"));

        var response = await browser.Get("/privacy");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Confidentialité", page.QuerySelector("h1")!.TextContent);
        Assert.Null(page.QuerySelector("nav"));
    }

    [Theory]
    [InlineData("/error/access-denied")]
    [InlineData("/error/signin-unavailable")]
    [InlineData("/profile/reset/done")]
    public async Task The_signed_out_pages_link_to_it(string path)
    {
        var page = await (await _app.CreateBrowser().Get(path)).ReadHtml();

        Assert.Equal("Confidentialité", page.QuerySelector("main a[href='/privacy']")!.TextContent);
    }

    [Fact]
    public async Task The_profile_links_to_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();

        Assert.Equal("Confidentialité", page.QuerySelector("main a[href='/privacy']")!.TextContent.Trim());
    }
}
