using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #124: each athlete chooses the time zone that defines "now" and "today" for them.
public class ProfileTimeZoneTests(PostgresServer postgres) : IAsyncLifetime
{
    // 14 hours ahead of UTC: its date differs from the one in Paris for half of every day.
    private const string Far = "Pacific/Kiritimati";

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_profile_lists_the_IANA_zones_with_the_configured_one_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/profile/time-zone");

        var zones = page.QuerySelectorAll("select#zone option").Select(o => o.TextContent).ToList();
        Assert.Superset(new HashSet<string> { "America/Montreal", "Asia/Tokyo", "Europe/Paris", Far }, zones.ToHashSet());
        Assert.Equal("Europe/Paris", Chosen(page));
    }

    [Fact]
    public async Task Now_and_today_are_in_the_zone_I_chose_and_in_mine_only()
    {
        var mine = await _app.SignedInBrowser(StubUser.Member("zone-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("zone-b", "B"));

        var saved = await Choose(mine, Far);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var profile = await Page(mine, saved.Headers.Location!.OriginalString);
        Assert.Equal("Fuseau enregistré.", profile.QuerySelector("[role=status]")!.TextContent.Trim());
        Assert.Contains(Far, profile.QuerySelector("a[href='/profile/time-zone']")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(Far, Chosen(await Page(mine, "/profile/time-zone")));
        Assert.Equal(Minute(Now(Far)), DateOn(await Page(mine, "/sessions/new")));
        Assert.Equal(Minute(Now("Europe/Paris")), DateOn(await Page(other, "/sessions/new")));
        Assert.Equal(Now(Far).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), DateOn(await Page(mine, "/prs/new")));
        // #257: a time still to come in my zone plans the session.
        Assert.True(await Planned(mine, await Log(mine, Now(Far).AddMinutes(1))));
        Assert.False(await Planned(mine, await Log(mine, Now(Far))));
        // For the other athlete, in Paris, the same time has not come yet.
        Assert.True(await Planned(other, await Log(other, Now(Far))));
    }

    private static async Task<bool> Planned(HttpClient browser, HttpResponseMessage saved)
    {
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var location = saved.Headers.Location!.OriginalString;
        var card = (await Page(browser, location)).QuerySelector($"#{location[(location.IndexOf('#') + 1)..]}")!;
        return card.ClassList.Contains("planned");
    }

    [Fact]
    public async Task Changing_the_zone_keeps_the_dates_and_times_already_saved()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Log(browser, new DateTime(2026, 12, 3, 18, 30, 0));
        var id = Html.SessionId(saved.Headers.Location!.OriginalString);

        await Choose(browser, "America/Montreal");

        Assert.Equal("2026-12-03T18:30", DateOn(await Page(browser, $"/sessions/{id}/edit")));
    }

    [Fact]
    public async Task A_zone_off_the_list_is_refused_and_nothing_changes()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Choose(browser, "Mars/Olympus_Mons")).ReadHtml();

        Assert.Equal("Choisis un fuseau de la liste.", page.QuerySelector("[role=alert]")!.TextContent.Trim());
        Assert.Equal("Europe/Paris", Chosen(await Page(browser, "/profile/time-zone")));
    }

    private DateTime Now(string zone) => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static string? Chosen(IHtmlDocument page) => page.QuerySelector("select#zone option[selected]")?.TextContent;

    private static string? DateOn(IHtmlDocument page) => page.QuerySelector("input#date")!.GetAttribute("value");

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path) => await (await browser.Get(path)).ReadHtml();

    private static async Task<HttpResponseMessage> Choose(HttpClient browser, string zone) =>
        await browser.Post("/profile/time-zone", await browser.AntiforgeryToken("/profile"), ("Zone", zone));

    private static async Task<HttpResponseMessage> Log(HttpClient browser, DateTime at) =>
        await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", Minute(at)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
}
