using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1139: what the site says of the Android app before a switch, to whom, and the message of a switch undone.
public sealed class ProposeTheAppTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Android = "Mozilla/5.0 (Linux; Android 16; Pixel 9) AppleWebKit/537.36 Chrome/140.0 Mobile Safari/537.36";
    private const string IPhone = "Mozilla/5.0 (iPhone; CPU iPhone OS 19_0 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1";
    private const string Computer = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36";
    private const string Play = "https://play.example/internal-test";
    private const string Invited = "app_invited_at = '2027-01-09T08:00:00Z'";
    private const string Undone = "switch_undone_at = '2027-01-18T10:00:00Z', undone_switched_at = '2027-01-12T18:21:00Z'";

    private readonly ChalkerFactory _app = new(postgres);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Auth:SessionLifetime"] = "400.00:00:00";
        _app.Settings["Chalker:AndroidApp:Url"] = Play;
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 20, 9, 0, 0, TimeSpan.Zero));
        return _app.InitializeAsync();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData(Android, "time_zone = time_zone")]
    [InlineData(IPhone, Invited)]
    [InlineData(IPhone, "read_only_from = '2027-01-25'")]
    [InlineData(Computer, Invited)]
    [InlineData(Computer, "read_only_from = '2027-01-25'")]
    [InlineData(null, Invited)]
    public async Task Nobody_else_hears_of_the_app(string? phone, string state)
    {
        var browser = await Browser(phone, state);

        Assert.Null(await Notice(browser));
        Assert.Null((await Read(browser, "/profile")).QuerySelector("a[href='/get-the-app']"));
        Assert.Equal("/", (await browser.Get("/get-the-app")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Without_the_setting_the_site_never_speaks_of_it()
    {
        _app.Settings.Remove("Chalker:AndroidApp:Url");
        var browser = await Browser(Android, Invited);

        Assert.Null(await Notice(browser));
        Assert.Equal("/", (await browser.Get("/get-the-app")).Headers.Location!.OriginalString);
        var other = _app.CreateBrowser();
        other.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        Assert.Equal("/start", (await _app.SignIn(other, StubUser.Member("b"))).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Later_hides_the_invitation_for_14_days_and_the_third_time_for_good()
    {
        var browser = await Browser(Android, Invited);
        var revision = await Column("site_revision");
        for (var time = 1; time <= 3; time++)
        {
            var notice = (await Notice(browser))!;
            Assert.Equal("Chalker existe en appli Android", notice.QuerySelector(".alert-title")!.TextContent);
            Assert.Equal("/get-the-app", notice.QuerySelector("a")!.GetAttribute("href"));

            // Pressed twice, it counts once.
            await Close(browser, "Invitation");
            await Close(browser, "Invitation");
            Assert.Equal(time, await Column("app_later_count"));
            Assert.Null(await Notice(browser));
            _app.Time.Advance(TimeSpan.FromDays(14) - TimeSpan.FromMinutes(1));
            Assert.Null(await Notice(browser));
            _app.Time.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Null(await Notice(browser));
        Assert.NotNull((await Read(browser, "/profile")).QuerySelector("a[href='/get-the-app']"));
        // Not a change of the logbook: a copy made before stays up to date.
        Assert.Equal(revision, await Column("site_revision"));
    }

    [Fact]
    public async Task The_page_of_the_app_leads_to_google_play()
    {
        var browser = await Browser(Android, Invited);

        var page = await Read(browser, "/get-the-app");

        Assert.Equal("Installer l’appli", page.QuerySelector("h1")!.TextContent);
        Assert.Equal(Play, page.QuerySelector("ol a")!.GetAttribute("href"));
        Assert.Equal(3, page.QuerySelectorAll("ol > li").Length);
    }

    [Fact]
    public async Task An_agreed_day_is_announced_30_days_then_7_days_before()
    {
        // The invitation says that nothing presses: it gives way to the date.
        var browser = await Browser(Android, Invited + ", read_only_from = '2027-02-20'");
        Assert.Null(await Notice(browser));

        _app.Time.Advance(TimeSpan.FromDays(1));
        Assert.Equal("Le site passe en lecture seule le 20 février 2027", (await Notice(browser))!.QuerySelector(".alert-title")!.TextContent);
        await Close(browser, "ReadOnlySoon");
        Assert.Null(await Notice(browser));

        _app.Time.Advance(TimeSpan.FromDays(22));
        Assert.Null(await Notice(browser));
        _app.Time.Advance(TimeSpan.FromDays(1));
        Assert.NotNull(await Notice(browser));
        await Close(browser, "ReadOnlySoon");
        Assert.Null(await Notice(browser));

        // The day itself: read only, with the way to the app.
        _app.Time.Advance(TimeSpan.FromDays(7));
        Assert.Equal("Voir l’appli", (await Read(browser, "/")).QuerySelector("main .alert a[href='/get-the-app']")!.TextContent);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/get-the-app")).StatusCode);
    }

    [Theory]
    [InlineData(Android)]
    [InlineData(IPhone)]
    [InlineData(Computer)]
    public async Task A_switch_undone_is_said_once_on_every_device(string phone)
    {
        var browser = await Browser(phone, Invited + ", " + Undone);

        var notice = (await Notice(browser))!;
        Assert.Equal("Tu peux de nouveau noter ici", notice.QuerySelector(".alert-title")!.TextContent);
        Assert.Contains("a été annulé le 18 janv. 2027", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("depuis le 12 janv. 2027 n’est pas sur le site", notice.TextContent, StringComparison.Ordinal);
        await Close(browser, "Undone");

        Assert.NotEqual("Undone", (await Notice(browser))?.GetAttribute("data-switch-notice"));
    }

    [Fact]
    public async Task Undone_after_the_agreed_day_the_site_does_not_say_that_one_can_note()
    {
        var browser = await Browser(Android, Undone + ", read_only_from = '2027-01-19'");

        Assert.Null(await Notice(browser));
    }

    [Fact]
    public async Task The_messages_of_one_athlete_are_theirs_alone()
    {
        var first = await Browser(Android, Invited);
        var second = await _app.SignedInBrowser(StubUser.Member("b"));
        second.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        await Sql(Invited);

        await Close(second, "Invitation");

        Assert.NotNull(await Notice(first));
        Assert.Null(await Notice(second));
    }

    [Fact]
    public async Task A_first_sign_in_on_android_creates_nothing_before_the_choice_of_the_site()
    {
        var browser = _app.CreateBrowser();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        Assert.Equal("/start/app", (await _app.SignIn(browser, StubUser.Member())).Headers.Location!.OriginalString);
        Assert.Equal(0, await Athletes());

        // Whatever they open leads back to the choice, and the site still has nothing.
        foreach (var path in new[] { "/", "/sessions", "/start", "/profile" })
        {
            Assert.Equal("/start/app", new Uri(ChalkerFactory.PublicUrl, (await browser.Get(path)).Headers.Location!).AbsolutePath);
        }

        var page = await Read(browser, "/start/app");
        Assert.Equal(Play, page.QuerySelector("main a.btn-primary")!.GetAttribute("href"));
        Assert.Equal(0, await Athletes());

        // « Continuer sur le site »: the sign-in again, then the welcome page of today.
        var challenge = await browser.Post("/start/app", await browser.AntiforgeryToken("/start/app"));
        var callback = await _app.Callback(browser, StubUser.Member(), challenge);
        Assert.Equal("/start", callback.Headers.Location!.OriginalString);
        Assert.Equal(1, await Athletes());
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/start")).StatusCode);
        Assert.Equal("/", (await browser.Get("/start/app")).Headers.Location!.OriginalString);
        Assert.Equal("/", (await _app.SignIn(Again(), StubUser.Member())).Headers.Location!.OriginalString);

        HttpClient Again()
        {
            var again = _app.CreateBrowser();
            again.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
            return again;
        }
    }

    [Theory]
    [InlineData(IPhone)]
    [InlineData(Computer)]
    public async Task Elsewhere_the_first_sign_in_is_that_of_today(string phone)
    {
        var browser = _app.CreateBrowser();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd(phone);

        Assert.Equal("/start", (await _app.SignIn(browser, StubUser.Member())).Headers.Location!.OriginalString);
        Assert.Equal(1, await Athletes());
    }

    [Fact]
    public async Task Whoever_is_not_a_member_still_gets_the_refusal_on_android()
    {
        var browser = _app.CreateBrowser();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd(Android);
        await _app.SignIn(browser, StubUser.Member() with { Groups = [] });

        Assert.Equal("/error/access-denied", new Uri(ChalkerFactory.PublicUrl, (await browser.Get("/")).Headers.Location!).AbsolutePath);
        Assert.Equal("/", (await browser.Get("/start/app")).Headers.Location!.OriginalString);
        Assert.Equal(0, await Athletes());
    }

    /// <summary>Signed in as an athlete who exists, then on that phone.</summary>
    private async Task<HttpClient> Browser(string? phone, string state)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Sql(state);
        if (phone is not null)
        {
            browser.DefaultRequestHeaders.UserAgent.ParseAdd(phone);
        }

        return browser;
    }

    private static async Task<IHtmlDocument> Read(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task<AngleSharp.Dom.IElement?> Notice(HttpClient browser) => (await Read(browser, "/")).QuerySelector("[data-switch-notice]");

    private static async Task Close(HttpClient browser, string notice) =>
        Assert.Equal("/", (await browser.Post("/?handler=Notice", await browser.AntiforgeryToken("/profile"), ("notice", notice))).Headers.Location!.OriginalString);

    private async Task Sql(string state) => await Run("update athletes set " + state);

    /// <summary>The text of these tests, on their own database.</summary>
    private async Task<object?> Run(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var connection = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.GetDbConnection();
        await connection.OpenAsync(Cancel);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(Cancel);
    }

    private async Task<int> Athletes()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.CountAsync(Cancel);
    }

    private async Task<long> Column(string name) => (long)(await Run($"select {name}::bigint from athletes"))!;
}
