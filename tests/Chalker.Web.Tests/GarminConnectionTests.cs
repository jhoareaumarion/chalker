using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #948, ADR 0062 section 7: connect and disconnect Garmin, through a stub of Open Wearables, with its switch on.
public class GarminConnectionTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Return = "https://chalker.test/profile/garmin/return";
    private const string All = "ACTIVITY_EXPORT HEALTH_EXPORT HISTORICAL_DATA_EXPORT";

    private readonly StubOpenWearables _wearables = new();
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Settings["Chalker:Wearables:GarminEnabled"] = "true";
        _app.Wearables = _wearables;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
    }

    [Fact]
    public async Task Connecting_from_the_tile_goes_to_Garmin_and_comes_back_to_Profil_connected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var tile = (await Page(browser, "/profile/apps")).QuerySelectorAll(".app-tile").Single(t => t.QuerySelector("h3")!.TextContent == "Garmin Connect");
        Assert.Equal("/profile/garmin/connect", tile.QuerySelector("h3 a")!.GetAttribute("href"));
        var connect = await Page(browser, "/profile/garmin/connect");
        Assert.Equal("Connecter Garmin", connect.QuerySelector("h1")!.TextContent);
        Assert.Equal(
            ["tes entraînements, avec leur durée, leur distance, leur fréquence cardiaque et ton temps par zone", "tes nuits, avec leur durée, ta VFC et ta fréquence cardiaque"],
            connect.QuerySelectorAll("ul.bullets li").Select(l => l.TextContent));
        Assert.Contains(connect.QuerySelectorAll("p"), p => p.TextContent.Contains("rien d'avant la connexion n'arrive", StringComparison.Ordinal));
        Assert.Contains(connect.QuerySelectorAll("p"), p => p.TextContent.Contains("Tu peux y refuser tes activités ou tes données de santé", StringComparison.Ordinal));
        Assert.NotNull(connect.QuerySelector("form a.text-link[href='/privacy']"));

        var leaving = await Connect(browser);

        var state = _wearables.States.Single();
        Assert.Equal(StubOpenWearables.GarminConsent + state, leaving.Headers.Location!.AbsoluteUri);
        var user = _wearables.Users.Single();
        Assert.Contains(_wearables.Requests, r => r.PathAndQuery == $"/api/v1/oauth/garmin/authorize?user_id={user}&redirect_uri={Uri.EscapeDataString(Return)}");
        Assert.Contains(leaving.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-chalker-garmin=", StringComparison.Ordinal));
        // Garmin's consent redirects to its sign-in, on another host: the browser checks the whole chain (#876).
        Assert.Contains("https://connect.garmin.com https://sso.garmin.com", connectCsp(await browser.Get("/profile/garmin/connect")), StringComparison.Ordinal);

        var back = await browser.Get($"/profile/garmin/return?code=the-code&state={state}");

        Assert.Equal("/profile?garmin=connected", back.Headers.Location!.OriginalString);
        var athlete = await Athlete();
        Assert.NotNull(athlete.GarminConnectedAt);
        Assert.Null(athlete.PolarConnectedAt);
        Assert.Null(athlete.WithingsConnectedAt);
        _wearables.GarminConnections[user] = ("active", new DateTimeOffset(2026, 12, 21, 17, 59, 0, TimeSpan.Zero));
        _wearables.GarminScopes[user] = All;
        var profile = await Page(browser, "/profile?garmin=connected");
        Assert.StartsWith("Garmin est connecté. Tes entraînements et tes nuits arrivent à partir de maintenant", Alert(profile, ".alert-success[role=status]"), StringComparison.Ordinal);
        var item = Assert.Single(profile.QuerySelectorAll("section[aria-labelledby=h-connections] li"));
        Assert.Equal(("/profile/garmin", "Garmin Connect"), (item.QuerySelector("a.row")!.GetAttribute("href"), item.QuerySelector(".row-title")!.TextContent));
        Assert.StartsWith("Synchro ", item.QuerySelector(".muted")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("Déconnecter Garmin", item.QuerySelector(":scope > a.btn-danger")!.GetAttribute("aria-label"));

        static string connectCsp(HttpResponseMessage response) => response.Headers.GetValues("Content-Security-Policy").Single();
    }

    [Theory]
    [InlineData("HEALTH_EXPORT", "Tes entraînements n'arrivent pas", "Tes nuits arrivent.")]
    [InlineData("ACTIVITY_EXPORT COURSE_IMPORT", "Tes nuits n'arrivent pas", "Tes entraînements arrivent.")]
    [InlineData("COURSE_IMPORT", "Rien n'arrive de Garmin", "autorise les deux.")]
    public async Task A_refused_permission_is_said_and_Profil_does_not_claim_that_everything_arrives(string scope, string title, string says)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.GarminConnections[user] = ("active", _app.Time.GetUtcNow());
        _wearables.GarminScopes[user] = scope;

        var profile = await Page(browser, "/profile?garmin=connected");

        Assert.Empty(profile.QuerySelectorAll(".alert-success"));
        Assert.Contains("n'a pas l'autorisation de tout envoyer", profile.QuerySelector("main .alert[role=status]")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Accès partiel", profile.QuerySelector("section[aria-labelledby=h-connections] .tag-modified")!.TextContent.Trim());
        var warning = (await Page(browser, "/profile/garmin")).QuerySelector(".alert-warn")!;
        Assert.Equal(title, warning.QuerySelector(".alert-title")!.TextContent);
        Assert.Contains(says, warning.TextContent, StringComparison.Ordinal);
        Assert.Equal(("/profile/garmin/connect", "Reconnecter Garmin"), (warning.QuerySelector("a")!.GetAttribute("href"), warning.QuerySelector("a")!.TextContent));

        // Given back at Garmin: Open Wearables keeps the new permissions, and nothing is said any more.
        _wearables.GarminScopes[user] = All;
        Assert.Null((await Page(browser, "/profile/garmin")).QuerySelector(".alert-warn"));
        // Unknown: nothing is claimed either way.
        _wearables.GarminScopes.TryRemove(user, out _);
        Assert.Null((await Page(browser, "/profile/garmin")).QuerySelector(".alert-warn"));
    }

    [Fact]
    public async Task The_page_of_the_watch_is_Polars_with_Garmins_name_and_keeps_a_sensor_of_its_own()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.GarminConnections[user] = ("active", new DateTimeOffset(2026, 12, 21, 17, 59, 0, TimeSpan.Zero));
        _wearables.PolarConnections[user] = ("active", new DateTimeOffset(2026, 12, 21, 17, 59, 0, TimeSpan.Zero));

        var garmin = await Page(browser, "/profile/garmin");
        var polar = await Page(browser, "/profile/polar");

        Assert.Equal("Garmin Connect", garmin.QuerySelector("h1")!.TextContent);
        Assert.Contains("Connecté · dernière synchro le 21 déc. 2026 à 18:59", garmin.QuerySelector(".card .muted")!.TextContent, StringComparison.Ordinal);
        // One screen for every watch: the same tags and classes, the same words but the name.
        Assert.Equal(Shape(polar), Shape(garmin));
        Assert.Equal(Words(polar), Words(garmin).Replace("Garmin Connect", "Polar", StringComparison.Ordinal).Replace("Garmin", "Polar", StringComparison.Ordinal));

        var saved = await browser.Post("/profile/garmin", await browser.AntiforgeryToken("/profile/garmin"), ("Sensor", "wrist"));

        Assert.Equal("/profile/garmin?saved=true", saved.Headers.Location!.OriginalString);
        Assert.Equal("wrist", (await Page(browser, "/profile/garmin")).QuerySelector("input[name=Sensor]:checked")!.GetAttribute("value"));
        var athlete = await Athlete();
        Assert.Equal(("wrist", null), (athlete.GarminSensor, athlete.PolarSensor));
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile/garmin", await browser.AntiforgeryToken("/profile/garmin"), ("Sensor", "elbow"))).StatusCode);

        static string Shape(IHtmlDocument page) => string.Join("\n", page.QuerySelectorAll("main *").Select(e => e.LocalName + "." + e.ClassName));
        static string Words(IHtmlDocument page) => string.Join(" ", page.QuerySelector("main")!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [InlineData("refused")]
    [InlineData("expired")]
    [InlineData("no-answer")]
    public async Task A_refusal_an_expired_link_or_a_failure_says_so_and_stores_nothing(string failure)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        _wearables.Faults["/api/v1/oauth/garmin/callback"] = failure switch
        {
            "expired" => () => StubOpenWearables.Json(HttpStatusCode.BadRequest, new { detail = "Invalid or expired state" }),
            "no-answer" => StubOpenWearables.Throw,
            _ => () => throw new InvalidOperationException("A refusal is not handed over"),
        };

        var back = await browser.Get($"/profile/garmin/return?{(failure == "refused" ? "error=access_denied" : "code=c")}&state={state}");

        Assert.Equal($"/profile?garmin={(failure == "refused" ? "refused" : "failed")}", back.Headers.Location!.OriginalString);
        Assert.Null((await Athlete()).GarminConnectedAt);
        Assert.Equal(
            failure == "refused" ? "Garmin n'est pas connecté. Rien n'a changé dans Chalker." : "Garmin n'a pas pu être connecté. Rien n'a changé dans Chalker. Réessaie.",
            Alert(await Page(browser, back.Headers.Location!.OriginalString), ".alert[role]"));
    }

    [Theory]
    [InlineData("garmin", "stub-state-forged")]
    [InlineData("polar", null)]
    public async Task A_state_that_is_forged_or_given_for_another_app_connects_nothing_and_sends_nothing(string app, string? forged)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser, app);
        var state = forged ?? _wearables.States.Single();
        _wearables.Clear();

        var back = await browser.Get($"/profile/garmin/return?code=c&state={state}");

        Assert.Equal("/profile?garmin=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
        Assert.Null((await Athlete()).GarminConnectedAt);
    }

    [Fact]
    public async Task Disconnecting_deletes_Garmins_data_and_keeps_Withings_and_Polar()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        foreach (var other in new[] { "withings", "polar" })
        {
            await Connect(browser, other);
            await browser.Get($"/profile/{other}/return?code=c&state={_wearables.States.Last()}");
        }

        var user = await Connected(browser);
        _wearables.Connections[user] = _wearables.PolarConnections[user] = _wearables.GarminConnections[user] = ("active", null);
        var question = await Page(browser, "/profile/garmin/disconnect");
        Assert.Equal("Déconnecter Garmin\u202f?", question.QuerySelector("h1")!.TextContent);
        Assert.Contains("Chalker retire aussi son accès chez Garmin.", question.QuerySelector(".alert-warn")!.TextContent, StringComparison.Ordinal);
        _wearables.Clear();

        var done = await browser.Post("/profile/garmin/disconnect", await browser.AntiforgeryToken("/profile/garmin/disconnect"));

        Assert.Equal("/profile?garmin=disconnected", done.Headers.Location!.OriginalString);
        Assert.Equal($"/api/v1/users/{user}/connections/garmin/data", Assert.Single(_wearables.Requests, r => r.Method == HttpMethod.Delete).PathAndQuery);
        var athlete = await Athlete();
        Assert.Null(athlete.GarminConnectedAt);
        Assert.NotNull(athlete.PolarConnectedAt);
        Assert.NotNull(athlete.WithingsConnectedAt);
        var profile = await Page(browser, done.Headers.Location!.OriginalString);
        Assert.StartsWith("Garmin est déconnecté.", Alert(profile, ".alert-success"), StringComparison.Ordinal);
        Assert.Equal(["Withings", "Polar"], profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row-title").Select(t => t.TextContent));
    }

    [Fact]
    public async Task An_access_withdrawn_at_Garmin_shows_in_Profil()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.GarminConnections[user] = ("revoked", null);

        Assert.NotNull((await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-connections] a.row[href='/profile/garmin'] .tag-modified"));
        Assert.Equal("/profile/garmin/connect", (await Page(browser, "/profile/garmin")).QuerySelector("a[aria-label='Reconnecter Garmin']")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_reset_deletes_the_Open_Wearables_user_Garmin_included()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.GarminConnections[user] = ("active", null);
        _wearables.Clear();

        await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Contains(_wearables.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery == $"/api/v1/users/{user}");
        Assert.False(_wearables.GarminConnections.ContainsKey(user));
    }

    [Fact]
    public async Task No_athlete_reaches_the_Garmin_connection_or_sensor_of_another()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var userA = await Connected(a);
        _wearables.GarminConnections[userA] = ("active", null);
        await a.Post("/profile/garmin", await a.AntiforgeryToken("/profile/garmin"), ("Sensor", "chest"));
        var cookie = (await Connect(a)).Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-chalker-garmin=", StringComparison.Ordinal)).Split(';')[0];
        var stateA = _wearables.States.Last();
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        _wearables.Clear();

        Assert.Empty((await Page(b, "/profile")).QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
        Assert.Equal("/profile", (await b.Get("/profile/garmin")).Headers.Location!.OriginalString);
        await b.Post("/profile/garmin", await b.AntiforgeryToken("/profile/target"), ("Sensor", "wrist"), ("user_id", userA.ToString()));
        await b.Post("/profile/garmin/disconnect", await b.AntiforgeryToken("/profile/garmin/disconnect"), ("user_id", userA.ToString()));
        // A's cookie and state in B's hands connect nothing.
        using var stolen = new HttpRequestMessage(HttpMethod.Get, new Uri($"/profile/garmin/return?code=c&state={stateA}", UriKind.Relative));
        stolen.Headers.Add("Cookie", cookie);
        Assert.Equal("/profile?garmin=failed", (await b.SendAsync(stolen, TestContext.Current.CancellationToken)).Headers.Location!.OriginalString);

        Assert.All(_wearables.Requests, r => Assert.DoesNotContain(userA.ToString(), r.PathAndQuery + r.Body, StringComparison.Ordinal));
        Assert.Null((await Athlete("athlete-b")).GarminConnectedAt);
        var athleteA = await Athlete("athlete-a");
        Assert.Equal("chest", athleteA.GarminSensor);
        Assert.NotNull(athleteA.GarminConnectedAt);
    }

    [Fact]
    public async Task The_code_and_the_state_are_never_logged()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        const string code = "secret-garmin-code-4242";

        await browser.Get($"/profile/garmin/return?code={code}&state={state}");

        var logs = _app.Logs.Lines.ToList();
        Assert.Contains(logs, l => l.Contains("connected Garmin", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(code, StringComparison.Ordinal) || l.Contains(state, StringComparison.Ordinal));
    }

    private async Task<Guid> Connected(HttpClient browser)
    {
        await Connect(browser);
        var back = await browser.Get($"/profile/garmin/return?code=the-code&state={_wearables.States.Last()}");
        Assert.Equal("/profile?garmin=connected", back.Headers.Location!.OriginalString);
        return (await Athlete()).WearablesUserId!.Value;
    }

    private static async Task<HttpResponseMessage> Connect(HttpClient browser, string app = "garmin") =>
        await browser.Post($"/profile/{app}/connect", await browser.AntiforgeryToken($"/profile/{app}/connect"));

    private async Task<Domain.Athlete> Athlete(string subject = "athlete-a")
    {
        using var scope = _app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.AsNoTracking().SingleAsync(a => a.Subject == subject);
    }

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static string Alert(IHtmlDocument page, string selector) => page.QuerySelector("main " + selector)!.TextContent.Trim();
}

// #948, ADR 0062 section 7: without its setting, Garmin stays « Bientôt » and its addresses do not exist.
public class GarminSwitchedOffTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task The_tile_says_soon_the_addresses_answer_404_and_the_policy_does_not_name_Garmin()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var apps = await browser.Get("/profile/apps");

        Assert.DoesNotContain("garmin", apps.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        var tile = (await apps.ReadHtml()).QuerySelectorAll(".app-tile").Single(t => t.QuerySelector("h3")!.TextContent == "Garmin Connect");
        Assert.Equal("Bientôt", tile.QuerySelector(".app-tile-foot")!.TextContent.Trim());
        Assert.Empty(tile.QuerySelectorAll("a"));
        foreach (var path in new[] { "/profile/garmin", "/profile/garmin/connect", "/profile/garmin/disconnect", "/profile/garmin/return?code=c&state=s" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.Get(path)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Post("/profile/garmin/connect", await browser.AntiforgeryToken("/profile/polar/connect"))).StatusCode);
        Assert.Empty(_wearables.Requests);
    }
}
