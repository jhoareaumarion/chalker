using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #53: the home page laid out as my dashboard, with blank pages behind every tab.
public class HomePageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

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

    [Fact]
    public async Task Below_the_greeting_are_three_blank_blocks_and_one_wide_one_hidden_from_assistive_technology()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var dash = page.QuerySelector("main .dash")!;
        Assert.Equal("true", dash.GetAttribute("aria-hidden"));
        Assert.NotNull(dash.PreviousElementSibling!.QuerySelector("h1"));
        Assert.Equal(4, dash.Children.Length);
        Assert.All(dash.Children, block =>
        {
            Assert.Contains("dash-slot", block.ClassList);
            Assert.Empty(block.Children);
            Assert.Empty(block.TextContent.Trim());
            Assert.False(block.HasAttribute("tabindex"));
        });
        Assert.Equal([false, false, false, true], dash.Children.Select(b => b.ClassList.Contains("dash-slot-wide")));
        Assert.Empty(dash.QuerySelectorAll("a, button, input, select, textarea, [tabindex], [contenteditable]"));
    }

    [Fact]
    public async Task The_home_page_is_the_same_with_or_without_records()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var before = (await (await browser.Get("/")).ReadHtml()).QuerySelector("main")!.InnerHtml;

        var token = await browser.AntiforgeryToken("/prs/new");
        var recorded = await browser.Post("/prs/new", token, ("Lift", (await LiftId("back squat")).ToString()), ("Reps", "1"), ("Load", "100"), ("Date", "2026-03-01"));
        Assert.Equal(HttpStatusCode.Redirect, recorded.StatusCode);

        var after = (await (await browser.Get("/")).ReadHtml()).QuerySelector("main")!.InnerHtml;
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task The_navigation_has_four_destinations_in_order()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/")).ReadHtml();

        var links = page.QuerySelectorAll(".mainnav a");
        Assert.Equal(["/sessions", "/prs", "/skills", "/profile"], links.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Séances", "PRs", "Skills", "Profil"], links.Select(a => a.TextContent));
        Assert.Empty(page.QuerySelectorAll(".mainnav a[aria-current]"));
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

    [Theory]
    [InlineData("/sessions", "Séances")]
    [InlineData("/skills", "Skills")]
    public async Task A_destination_not_built_yet_shows_only_its_title(string path, string title)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(name: "Enzo Muzart"));

        var page = await (await browser.Get(path)).ReadHtml();

        Assert.Equal($"{title} · Chalker", page.Title);
        var main = page.QuerySelector("main")!;
        var heading = Assert.Single(main.Children);
        Assert.Equal("H1", heading.TagName);
        Assert.Equal(title, heading.TextContent);
        Assert.Equal(title, main.TextContent.Trim());
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
