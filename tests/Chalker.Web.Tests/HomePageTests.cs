using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #53, #168: the home page is my dashboard.
public class HomePageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task To_do_comes_right_after_the_greeting_and_the_banner_with_the_button_that_starts_a_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var today = page.QuerySelector("main section[aria-labelledby=h-todo]")!;
        Assert.Equal("À faire", today.QuerySelector("h2#h-todo")!.TextContent);
        Assert.Equal("Rien de prévu aujourd’hui.", today.QuerySelector("p.muted")!.TextContent);
        var button = today.QuerySelector(".btn-row a.btn.btn-primary")!;
        Assert.Equal("Nouvelle séance", button.TextContent.Trim());
        Assert.Equal("/sessions/choose", button.GetAttribute("href"));
        Assert.Contains("#i-plus", button.QuerySelector("use")!.GetAttribute("href"));
        Assert.Same(today, page.QuerySelector("main h1")!.ParentElement!.NextElementSibling!.NextElementSibling);
        Assert.Single(today.QuerySelectorAll(".btn-row a"));
    }

    [Fact]
    public async Task The_home_page_shows_today_in_French_and_greets_me_by_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(name: "Enzo Muzart"));

        var page = await (await browser.Get("/")).ReadHtml();

        var today = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));
        Assert.Equal(today.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR")), page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Bienvenue, Enzo Muzart", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("/", page.QuerySelector(".topbar a.brand")!.GetAttribute("href"));
    }

    [Theory]
    [InlineData("pulling:-1")]
    [InlineData("cardio:1")]
    [InlineData("pulling:2")]
    [InlineData("unknown:1")]
    [InlineData("pulling")]
    public async Task A_move_that_leads_nowhere_is_refused(string move)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/skills/order", await browser.AntiforgeryToken("/skills/order"), ("Move", move));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_navigation_has_five_destinations_with_home_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var links = page.QuerySelectorAll(".mainnav a");
        Assert.Equal(["/", "/sessions", "/prs", "/skills", "/profile"], links.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Accueil", "Séances", "Haltéro", "Skills", "Profil"], links.Select(a => a.TextContent));
        Assert.Equal("/", Assert.Single(page.QuerySelectorAll(".mainnav a[aria-current=page]")).GetAttribute("href"));
    }

    [Theory]
    [InlineData("/sessions")]
    [InlineData("/prs")]
    [InlineData("/skills")]
    [InlineData("/profile")]
    public async Task Every_navigation_destination_opens_a_page_marked_as_current(string path)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(path, page.QuerySelector(".mainnav a[aria-current=page]")!.GetAttribute("href"));
    }
}
