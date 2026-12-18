using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #27: add a lift that is missing from the catalogue.
public class AddLiftTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_new_name_is_added_for_every_athlete_and_its_author_is_recorded()
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));

        var added = await Add(author, "  Zercher squat ");

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        var page = await Page(author, added.Headers.Location!.OriginalString);
        Assert.Equal("Zercher squat", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("Zercher squat a été ajouté au catalogue. Tout le groupe peut maintenant le choisir.", page.QuerySelector(".alert-success")!.TextContent);

        var other = await _app.SignedInBrowser(StubUser.Member("other", "Otto Other"));
        var list = await Page(other, "/lifts");
        Assert.Contains("Zercher squat", list.QuerySelectorAll(".list .row-title").Select(e => e.TextContent));
        Assert.Equal("25 lifts", list.QuerySelector("[role=status]")!.TextContent.Trim());
        Assert.Contains("Zercher squat", (await Page(other, "/prs/new")).QuerySelectorAll("select#lift option").Select(o => o.TextContent));

        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var lift = await db.Movements.SingleAsync(m => m.NameKey == "zercher squat", TestContext.Current.CancellationToken);
        var authorId = await db.Athletes.Where(a => a.Subject == "author").Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(authorId, lift.CreatedByAthleteId);
        Assert.True(lift.IsLift);
    }

    [Theory]
    [InlineData("back squat")]
    [InlineData("  BACK SQUAT  ")]
    public async Task A_name_that_already_exists_is_refused_and_the_existing_lift_is_shown(string name)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Add(browser, name);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("« Back squat » existe déjà dans le catalogue.", page.QuerySelector("#lift-name-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("input#lift-name")!.GetAttribute("aria-invalid"));
        var open = page.QuerySelector("#ajouter a.btn")!;
        Assert.Equal("Ouvrir Back squat", open.TextContent.Trim());
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(open.GetAttribute("href")!)).StatusCode);
        Assert.Equal("24 lifts", page.QuerySelector("[role=status]")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_name_already_used_by_a_movement_that_is_not_a_lift_is_refused_without_a_link()
    {
        // Pull-up is a seeded movement that is not a lift (#60).
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Add(browser, "pull-up")).ReadHtml();

        Assert.Equal("« Pull-up » existe déjà dans le catalogue.", page.QuerySelector("#lift-name-err")!.TextContent);
        Assert.Null(page.QuerySelector("#ajouter a.btn"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" X ")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901")]
    public async Task A_name_outside_2_to_60_characters_is_refused(string name)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Add(browser, name)).ReadHtml();

        Assert.Equal("Le nom du lift fait de 2 à 60 caractères.", page.QuerySelector("#lift-name-err")!.TextContent);
        Assert.Equal("24 lifts", page.QuerySelector("[role=status]")!.TextContent.Trim());
    }

    [Fact]
    public async Task The_author_is_never_displayed_even_to_the_author()
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var lift = (await Add(author, "Zercher squat")).Headers.Location!.OriginalString.Split('?')[0];
        var other = await _app.SignedInBrowser(StubUser.Member("other", "Otto Other"));

        foreach (var browser in new[] { author, other })
        {
            foreach (var path in new[] { "/lifts", "/lifts?q=zercher", lift, "/prs/new" })
            {
                // The top bar shows the signed-in athlete's own name; the content never shows an author.
                var main = (await Page(browser, path)).QuerySelector("main")!.TextContent;
                Assert.DoesNotContain("Alice", main, StringComparison.Ordinal);
            }
        }

        Assert.DoesNotContain("Alice", await (await other.Get(lift)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Null((await Page(other, lift + "?added=true")).QuerySelector(".alert-success"));
    }

    [Fact]
    public async Task A_filter_without_match_offers_to_add_the_typed_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/lifts?q=zercher");

        Assert.Equal("zercher", page.QuerySelector("input#lift-name")!.GetAttribute("value"));
        Assert.EndsWith("Vérifie l'orthographe ou ajoute-le ci-dessous.", page.QuerySelector(".empty p")!.TextContent, StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> Add(HttpClient browser, string name)
    {
        // The token the add form itself holds, as a browser sends it: /lifts has other forms (sign-out) with their own.
        var page = await Page(browser, "/lifts");
        var token = page.QuerySelector("#ajouter form input[name=__RequestVerificationToken]")?.GetAttribute("value");
        Assert.False(string.IsNullOrEmpty(token), "The add form has no antiforgery token.");
        return await browser.Post("/lifts", token, ("NewName", name));
    }

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
