using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #828, ADR 0057: height and weight in Profil, typed by the athlete.
public class BodyMeasurementsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Profil_says_what_is_missing_and_leads_to_the_forms()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var section = (await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!;

        Assert.Equal("Taille et poids", section.QuerySelector("h2")!.TextContent);
        Assert.Equal([("/profile/height", "Taille", "À renseigner"), ("/profile/weight/new", "Poids", "À renseigner")], Rows(section));
        Assert.Contains("Aucun autre athlète ne voit ces mesures.", section.TextContent, StringComparison.Ordinal);
        Assert.Equal("/profile/weight/new", (await browser.Get("/profile/weight")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_height_is_saved_changed_and_removed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var empty = await Page(browser, "/profile/height");
        Assert.Equal("170", empty.QuerySelector("[data-measure]")!.GetAttribute("data-start"));
        Assert.Null(empty.QuerySelector("[formaction]"));

        var saved = await Send(browser, "/profile/height", ("Height", "178"));

        var page = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Equal("Taille enregistrée.", Status(page));
        Assert.Equal("178 cm", Rows(page.QuerySelector("section[aria-labelledby=h-body]")!)[0].Value);
        var form = await Page(browser, "/profile/height");
        Assert.Equal("178", form.QuerySelector("input#height")!.GetAttribute("value"));

        var removed = await Send(browser, form.QuerySelector("[formaction]")!.GetAttribute("formaction")!, ("Height", "178"));

        page = await Page(browser, removed.Headers.Location!.OriginalString);
        Assert.Equal("Taille retirée.", Status(page));
        Assert.Equal("À renseigner", Rows(page.QuerySelector("section[aria-labelledby=h-body]")!)[0].Value);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("251")]
    [InlineData("1,78")]
    public async Task A_height_out_of_bounds_is_refused_and_stays_in_the_field(string typed)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var refused = await Send(browser, "/profile/height", ("Height", typed));

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var page = await refused.ReadHtml();
        Assert.Equal("Écris ta taille en centimètres, par exemple 178.", page.QuerySelector("#height-err span")!.TextContent);
        Assert.Equal("#height", page.QuerySelector(".error-summary a")!.GetAttribute("href"));
        Assert.Equal(typed, page.QuerySelector("input#height")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_first_weight_starts_from_tiles_and_the_next_from_the_last_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var first = await Page(browser, "/profile/weight/new");
        Assert.Equal(["50", "60", "70", "80", "90", "100", "110", "120"], first.QuerySelectorAll(".duration-tiles label").Select(l => l.TextContent));
        Assert.Equal(Iso(Today), first.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal(Iso(Today), first.QuerySelector("input#date")!.GetAttribute("max"));
        Assert.Equal("/profile", first.QuerySelector(".back-title a")!.GetAttribute("href"));

        var saved = await Add(browser, "74.5", Today);

        var history = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Equal("Poids enregistré\u00a0: 74,5 kg.", Status(history));
        Assert.Null((await Page(browser, "/profile/weight")).QuerySelector("[role=status].alert"));
        var next = await Page(browser, "/profile/weight/new");
        Assert.Empty(next.QuerySelectorAll(".duration-tiles"));
        Assert.Equal("74,5", next.QuerySelector("input#weight")!.GetAttribute("value"));
        Assert.Equal("/profile/weight", next.QuerySelector(".back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Profil_and_the_history_show_the_latest_day_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Add(browser, "74,5", new(2026, 3, 7));
        await Add(browser, "76", new(2026, 1, 5));

        Assert.Equal(("/profile/weight", "Poids", "74,5 kg · 7 mars 2026"), Rows((await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!)[1]);
        var history = await Page(browser, "/profile/weight");
        Assert.Equal(["74,5 kg", "76 kg"], Loads(history));
        Assert.Equal("Modifier le poids du 7 mars 2026, 74,5 kg", history.QuerySelector("li.record a")!.GetAttribute("aria-label"));
        Assert.DoesNotContain(history.QuerySelectorAll("main a"), a => a.TextContent.Contains("plus anciens", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_history_shows_30_weights_at_a_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile/height");
        for (var day = 1; day <= 31; day++)
        {
            await browser.Post("/profile/weight/new", token, ("Weight", "70"), ("Date", Iso(new(2026, 1, day))));
        }

        var page = await Page(browser, "/profile/weight");
        Assert.Equal(30, page.QuerySelectorAll("li.record").Length);
        var more = page.QuerySelectorAll("main a").Single(a => a.TextContent == "Afficher les poids plus anciens").GetAttribute("href")!;
        Assert.Equal("/profile/weight?shown=60#w-31", more);
        Assert.Equal(31, (await Page(browser, more.Split('#')[0])).QuerySelectorAll("li.record").Length);
    }

    [Fact]
    public async Task Another_weight_for_the_same_day_takes_its_place_and_says_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Add(browser, "75,4", new(2026, 3, 7));

        var saved = await Add(browser, "74,5", new(2026, 3, 7));

        var history = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Equal("Poids enregistré\u00a0: 74,5 kg. Il remplace celui que tu avais saisi pour ce jour (75,4 kg).", Status(history));
        Assert.Equal(["74,5 kg"], Loads(history));
    }

    [Fact]
    public async Task A_weight_is_corrected_and_one_moved_to_another_weights_day_takes_its_place()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Add(browser, "76", new(2026, 1, 5));
        await Add(browser, "74,5", new(2026, 3, 7));
        var edit = (await Page(browser, "/profile/weight")).QuerySelector("li.record a")!.GetAttribute("href")!;
        var form = await Page(browser, edit);
        Assert.Equal(("74,5", "2026-03-07"), (form.QuerySelector("input#weight")!.GetAttribute("value"), form.QuerySelector("input#date")!.GetAttribute("value")));

        await Send(browser, edit, ("Weight", "74,8"), ("Date", "2026-03-07"));
        Assert.Equal(["74,8 kg", "76 kg"], Loads(await Page(browser, "/profile/weight")));

        await Send(browser, edit, ("Weight", "74,8"), ("Date", "2026-01-05"));
        Assert.Equal(["74,8 kg"], Loads(await Page(browser, "/profile/weight")));
    }

    [Fact]
    public async Task A_refused_weight_changes_nothing_and_stays_in_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var refused = await Add(browser, "745", Today.AddDays(1));

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var page = await refused.ReadHtml();
        Assert.Equal(["#weight", "#date"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le poids doit être compris entre 20 et 300 kg, avec 1 décimale au plus.", page.QuerySelector("#weight-err span")!.TextContent);
        Assert.StartsWith("La date ne peut pas être dans le futur. Aujourd'hui\u00a0: ", page.QuerySelector("#date-err span")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("745", page.QuerySelector("input#weight")!.GetAttribute("value"));
        Assert.Equal("/profile/weight/new", (await browser.Get("/profile/weight")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_day_is_the_one_of_the_athletes_time_zone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // From 10 h UTC it is already the next day on Kiritimati (UTC+14), not in Paris. The clock only moves forward, and
        // by less than a day, which would end the sign-in session.
        var now = _app.Time.GetUtcNow();
        if (now.Hour < 11)
        {
            _app.Time.SetUtcNow(new DateTimeOffset(now.UtcDateTime.Date.AddHours(11), TimeSpan.Zero));
        }
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.TimeZone, "Pacific/Kiritimati"), TestContext.Current.CancellationToken);
        }

        var there = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(1);

        Assert.Equal(Iso(there), (await Page(browser, "/profile/weight/new")).QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal(HttpStatusCode.Redirect, (await Add(browser, "70", there)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Add(browser, "70", there.AddDays(1))).StatusCode);
    }

    [Fact]
    public async Task Deleting_asks_first_and_the_last_weight_leads_back_to_Profil()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Add(browser, "76", new(2026, 1, 5));
        await Add(browser, "74,5", new(2026, 3, 7));
        var delete = await DeleteLink(browser);
        Assert.Equal(["74,5 kg", "7 mars 2026"], (await Page(browser, delete)).QuerySelectorAll(".dl dd").Select(d => d.TextContent));

        var history = await Page(browser, (await Send(browser, delete)).Headers.Location!.OriginalString);
        Assert.Equal("Poids supprimé.", Status(history));
        Assert.Equal(["76 kg"], Loads(history));

        var last = await Send(browser, await DeleteLink(browser));
        Assert.StartsWith("/profile?", last.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal("Poids supprimé.", Status(await Page(browser, last.Headers.Location!.OriginalString)));
    }

    [Fact]
    public async Task Another_athlete_cannot_see_change_or_delete_my_weight() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            await Add(athleteA, "74,5", new(2026, 3, 7));
            var edit = (await Page(athleteA, "/profile/weight")).QuerySelector("li.record a")!.GetAttribute("href")!;
            var delete = edit.Replace("/edit", "/delete", StringComparison.Ordinal);
            return new IsolationCase(
                [(HttpMethod.Get, edit), (HttpMethod.Post, edit), (HttpMethod.Get, delete), (HttpMethod.Post, delete)],
                async owner => Assert.Equal(["74,5 kg"], Loads(await Page(owner, "/profile/weight"))));
        });

    [Fact]
    public async Task Another_athletes_profile_shows_none_of_my_measurements()
    {
        var mine = await _app.SignedInBrowser(StubUser.Member("body-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("body-b", "B"));
        await Send(mine, "/profile/height", ("Height", "178"));
        await Add(mine, "74,5", new(2026, 3, 7));

        Assert.All(Rows((await Page(other, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!), row => Assert.Equal("À renseigner", row.Value));
        // The same day for both: one weight a day is counted by athlete.
        Assert.Equal("Poids enregistré\u00a0: 90 kg.", Status(await Page(other, (await Add(other, "90", new(2026, 3, 7))).Headers.Location!.OriginalString)));
        Assert.Equal(["74,5 kg"], Loads(await Page(mine, "/profile/weight")));
    }

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Task<HttpResponseMessage> Add(HttpClient browser, string weight, DateOnly date) =>
        Send(browser, "/profile/weight/new", ("Weight", weight), ("Date", Iso(date)));

    private static async Task<HttpResponseMessage> Send(HttpClient browser, string path, params (string, string)[] fields) =>
        await browser.Post(path, await browser.AntiforgeryToken("/profile/height"), fields);

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task<string> DeleteLink(HttpClient browser)
    {
        var edit = (await Page(browser, "/profile/weight")).QuerySelector("li.record a")!.GetAttribute("href")!;
        return (await Page(browser, edit)).QuerySelector("a.btn-danger")!.GetAttribute("href")!;
    }

    private static string Status(IHtmlDocument page) => page.QuerySelector(".alert-success[role=status]")!.TextContent.Trim();

    private static IEnumerable<string> Loads(IHtmlDocument page) => page.QuerySelectorAll("li.record .record-load").Select(l => l.TextContent);

    private static List<(string Link, string Title, string Value)> Rows(AngleSharp.Dom.IElement section) =>
        [.. section.QuerySelectorAll("a.row").Select(a => (a.GetAttribute("href")!, a.QuerySelector(".row-title")!.TextContent, a.QuerySelector(".muted")!.TextContent))];
}
