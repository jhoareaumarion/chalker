using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #37: mark a skill as achieved, change it, remove it.
public class MarkSkillTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_form_of_an_available_skill_offers_today_as_date()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Get(browser, "/skills/ring-row");

        var date = page.QuerySelector("#date")!;
        Assert.Equal(date.GetAttribute("max"), date.GetAttribute("value"));
        Assert.Empty(page.QuerySelectorAll(".alert"));
        Assert.False(page.QuerySelector("details.mark-more")!.HasAttribute("open"));
    }

    [Fact]
    public async Task One_tap_marks_the_skill_as_achieved_today()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Get(browser, "/skills/ring-row");
        var quick = page.QuerySelector("main input[type=hidden][name=Date]")!.Closest("form")!;
        Assert.Equal("Acquis aujourd'hui", quick.QuerySelector("button")!.TextContent.Trim());
        var today = quick.QuerySelector("input[name=Date]")!.GetAttribute("value")!;
        Assert.Equal(page.QuerySelector("#date")!.GetAttribute("max"), today);

        var token = await browser.AntiforgeryToken("/profile");
        var response = await browser.Post("/skills/ring-row", token, ("Date", today));

        Assert.Equal("/skills/ring-row?marked=true", response.Headers.Location!.OriginalString);
        Assert.Equal(1, await Count());
    }

    [Fact]
    public async Task Marking_an_available_skill_achieves_it_and_says_what_it_unlocked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Mark(browser, "ring-row", "2026-06-27", "Enfin");

        Assert.Equal("/skills/ring-row?marked=true", response.Headers.Location!.OriginalString);
        var page = await Get(browser, "/skills/ring-row?marked=true");
        Assert.Equal("Acquis le 27 juin 2026", page.QuerySelector("p.state")!.TextContent.Trim());
        Assert.Equal("Nouveau skill disponible : Box pull-up.", page.QuerySelector("[role=status] p:not(.alert-title)")!.TextContent);
        Assert.Contains("Enfin", page.QuerySelector("[aria-labelledby=h-ach]")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(page.QuerySelectorAll("form[method=post] #date"));
    }

    [Fact]
    public async Task A_skill_with_two_prerequisites_becomes_available_only_with_both()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Mark(browser, "ring-dip", "2026-06-01", confirmed: true);
        Assert.Equal("Verrouillé", (await Get(browser, "/skills/ring-muscle-up")).QuerySelector("p.state")!.TextContent.Trim());

        await Mark(browser, "chest-to-bar-pull-up", "2026-06-02", confirmed: true);
        Assert.Equal("Disponible", (await Get(browser, "/skills/ring-muscle-up")).QuerySelector("p.state")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_locked_skill_asks_for_confirmation_and_leaves_its_prerequisites_unchanged()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var asked = await Mark(browser, "ring-muscle-up", "2026-06-27", "Gros kip");

        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var confirmation = await asked.ReadHtml();
        Assert.Equal("Marquer Ring muscle-up comme acquis ?", confirmation.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Ring dip", "Chest-to-bar pull-up"], confirmation.QuerySelectorAll(".alert li").Select(l => l.TextContent));
        Assert.Equal("Gros kip", confirmation.QuerySelector("input[name=Note]")!.GetAttribute("value"));
        Assert.Equal(0, await Count());

        await Mark(browser, "ring-muscle-up", "2026-06-27", "Gros kip", confirmed: true);

        var page = await Get(browser, "/skills/ring-muscle-up?marked=true");
        Assert.Equal("Acquis le 27 juin 2026", page.QuerySelector("p.state")!.TextContent.Trim());
        Assert.Contains("Les prérequis n'ont pas été modifiés.", page.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
        Assert.All(page.QuerySelectorAll(".mt-col.pre .mt-node"), n => Assert.DoesNotContain("is-achieved", n.ClassList));
        Assert.Equal(1, await Count());
    }

    [Theory]
    [InlineData("", "", "Indique la date.")]
    [InlineData("2999-01-01", "", "La date ne peut pas être dans le futur.")]
    [InlineData("2026-06-01", "long", "La note ne doit pas dépasser 300 caractères.")]
    public async Task A_wrong_date_or_note_is_refused(string date, string note, string message)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Mark(browser, "ring-row", date, note == "long" ? new string('a', 301) : note);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var refused = await response.ReadHtml();
        Assert.Equal(message, refused.QuerySelector(".error-msg")!.TextContent.Trim());
        Assert.True(refused.QuerySelector("details.mark-more")!.HasAttribute("open"));
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task Marking_twice_keeps_the_first_achievement()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Mark(browser, "ring-row", "2026-06-01");

        var again = await Mark(browser, "ring-row", "2026-07-01");

        Assert.Equal("/skills/ring-row", again.Headers.Location!.OriginalString);
        Assert.Equal(1, await Count());
    }

    [Fact]
    public async Task I_can_change_the_date_and_note()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Mark(browser, "ring-row", "2026-06-01", "Avant");
        Assert.Equal("2026-06-01", (await Get(browser, "/skills/ring-row/edit")).QuerySelector("#date")!.GetAttribute("value"));

        var token = await browser.AntiforgeryToken("/skills/ring-row/edit");
        await browser.Post("/skills/ring-row/edit", token, ("Date", "2026-05-02"), ("Note", "Après"));

        var page = await Get(browser, "/skills/ring-row");
        Assert.Equal("Acquis le 2 mai 2026", page.QuerySelector("p.state")!.TextContent.Trim());
        Assert.Contains("Après", page.QuerySelector("[aria-labelledby=h-ach]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task I_can_remove_it_after_confirmation_and_states_are_recalculated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Mark(browser, "ring-row", "2026-06-01");

        var confirmation = await Get(browser, "/skills/ring-row/remove");
        Assert.Equal("Retirer Ring row de tes skills acquis ?", confirmation.QuerySelector("h1")!.TextContent);
        Assert.Equal(1, await Count());

        var token = await browser.AntiforgeryToken("/skills/ring-row/remove");
        await browser.Post("/skills/ring-row/remove", token);

        Assert.Equal(0, await Count());
        Assert.Equal("Verrouillé", (await Get(browser, "/skills/box-pull-up")).QuerySelector("p.state")!.TextContent.Trim());
    }

    [Fact]
    public Task Another_athlete_cannot_read_or_change_my_achievement() =>
        _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            await Mark(athleteA, "ring-row", "2026-06-01", "Secret");
            return new IsolationCase(
                [
                    (HttpMethod.Get, "/skills/ring-row/edit"),
                    (HttpMethod.Post, "/skills/ring-row/edit"),
                    (HttpMethod.Get, "/skills/ring-row/remove"),
                    (HttpMethod.Post, "/skills/ring-row/remove"),
                ],
                async owner => Assert.Contains("Secret", (await Get(owner, "/skills/ring-row")).QuerySelector("main")!.TextContent, StringComparison.Ordinal));
        });

    private static async Task<HttpResponseMessage> Mark(HttpClient browser, string key, string date, string note = "", bool confirmed = false)
    {
        var token = await browser.AntiforgeryToken("/profile");
        return await browser.Post($"/skills/{key}", token, ("Date", date), ("Note", note), ("Confirmed", confirmed ? "true" : "false"));
    }

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM skill_achievements").SingleAsync(TestContext.Current.CancellationToken);
    }
}
