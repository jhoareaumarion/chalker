using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #862, ADR 0058: connect and disconnect Polar, through a stub of Open Wearables, with the same user as Withings.
public class PolarConnectionTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Return = "https://chalker.test/profile/polar/return";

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
    public async Task Connecting_from_the_tile_creates_the_user_goes_to_Polar_and_comes_back_to_Profil_connected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var tile = (await Page(browser, "/profile/apps")).QuerySelectorAll(".app-tile").Single(t => t.QuerySelector("h3")!.TextContent == "Polar");
        Assert.Equal("/profile/polar/connect", tile.QuerySelector("h3 a")!.GetAttribute("href"));
        var connect = await Page(browser, "/profile/polar/connect");
        Assert.Equal("Connecter Polar", connect.QuerySelector("h1")!.TextContent);
        Assert.Equal("Ce que Chalker fait de tes données", connect.QuerySelector("form a.text-link[href='/privacy']")!.TextContent);
        Assert.Equal(
            ["tes entraînements, avec leur durée, leur fréquence cardiaque et leurs calories", "ton sommeil, ta récupération nocturne, ta fréquence cardiaque et ton activité du jour"],
            connect.QuerySelectorAll("ul.bullets li").Select(l => l.TextContent));
        Assert.Contains(connect.QuerySelectorAll("p"), p => p.TextContent.Contains("il s'en servira dans une prochaine version", StringComparison.Ordinal));
        Assert.Contains(connect.QuerySelectorAll("p"), p => p.TextContent.Contains("Polar ne transmet pas ceux d'avant", StringComparison.Ordinal));
        Assert.Equal("Continuer vers Polar", connect.QuerySelector("form .actionbar button[type=submit]")!.TextContent);

        var leaving = await Connect(browser);

        Assert.Equal(HttpStatusCode.Redirect, leaving.StatusCode);
        var state = _wearables.States.Single();
        Assert.Equal(StubOpenWearables.PolarConsent + state, leaving.Headers.Location!.AbsoluteUri);
        var user = _wearables.Users.Single();
        Assert.Collection(
            _wearables.Requests,
            r => Assert.Equal((HttpMethod.Post, "/api/v1/users", "{}"), (r.Method, r.PathAndQuery, r.Body)),
            r => Assert.Equal($"/api/v1/oauth/polar/authorize?user_id={user}&redirect_uri={Uri.EscapeDataString(Return)}", r.PathAndQuery));
        var cookie = leaving.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-chalker-polar=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=lax", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain(state, cookie, StringComparison.OrdinalIgnoreCase);

        _wearables.Clear();
        var back = await browser.Get($"/profile/polar/return?code=the-code&state={state}");

        Assert.Equal("/profile?polar=connected", back.Headers.Location!.OriginalString);
        Assert.Equal($"/api/v1/oauth/polar/callback?code=the-code&state={state}", Assert.Single(_wearables.Requests).PathAndQuery);
        var athlete = await Athlete();
        Assert.NotNull(athlete.PolarConnectedAt);
        Assert.Null(athlete.WithingsConnectedAt);

        _wearables.PolarConnections[user] = ("active", new DateTimeOffset(2026, 12, 21, 14, 5, 0, TimeSpan.Zero));
        var profile = await Page(browser, "/profile?polar=connected");
        Assert.Equal("Polar est connecté. Tes entraînements seront collectés à partir de maintenant\u202f; Chalker s'en servira dans une prochaine version.", Alert(profile, ".alert-success[role=status]"));
        var item = Assert.Single(profile.QuerySelectorAll("section[aria-labelledby=h-connections] li"));
        var row = item.QuerySelector("a.row")!;
        Assert.Equal("/profile/polar", row.GetAttribute("href"));
        Assert.Equal("Polar", row.QuerySelector(".row-title")!.TextContent);
        Assert.Equal("", row.QuerySelector("img.app-icon")!.GetAttribute("alt"));
        var rowLogo = row.QuerySelector("img.app-icon")!.GetAttribute("src")!;
        Assert.StartsWith("/assets/polar.png?v=", rowLogo, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(rowLogo)).StatusCode);
        Assert.StartsWith("Synchro ", row.QuerySelector(".muted")!.TextContent.Trim(), StringComparison.Ordinal);
        // The ✕ is beside the link, not inside it.
        var disconnect = item.QuerySelector(":scope > a.btn-danger")!;
        Assert.Equal(("/profile/polar/disconnect", "Déconnecter Polar"), (disconnect.GetAttribute("href"), disconnect.GetAttribute("aria-label")));
        Assert.Equal("Connecté", (await Page(browser, "/profile/apps")).QuerySelectorAll(".app-tile")[^1].QuerySelector(".app-tile-foot .tag")!.TextContent.Trim());
    }

    [Fact]
    public async Task Connecting_Polar_after_Withings_reuses_the_user_and_both_are_listed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser, "withings");
        var withingsState = _wearables.States.Last();
        await browser.Get($"/profile/withings/return?code=c&state={withingsState}");
        var user = _wearables.Users.Single();
        _wearables.Connections[user] = ("active", null);
        _wearables.Clear();

        await Connected(browser);

        Assert.Single(_wearables.Users);
        Assert.DoesNotContain(_wearables.Requests, r => r.Method == HttpMethod.Post);
        _wearables.PolarConnections[user] = ("active", null);
        var profile = await Page(browser, "/profile");
        Assert.Equal(["Withings", "Polar"], profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row-title").Select(t => t.TextContent));
        // One read of Open Wearables for both rows.
        Assert.Single(_wearables.Requests, r => r.PathAndQuery.EndsWith("/connections", StringComparison.Ordinal));
        Assert.Equal(["withings", "polar"], profile.QuerySelectorAll("dialog[data-disconnect-dialog]").Select(d => d.GetAttribute("data-disconnect-dialog")));
    }

    [Theory]
    [InlineData("refused")]
    [InlineData("expired")]
    [InlineData("polar-fails")]
    [InlineData("no-answer")]
    public async Task A_refusal_an_expired_link_or_a_failure_comes_back_to_Profil_which_says_so_and_nothing_is_stored(string failure)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        _wearables.Faults["/api/v1/oauth/polar/callback"] = failure switch
        {
            "expired" => () => StubOpenWearables.Json(HttpStatusCode.BadRequest, new { detail = "Invalid or expired state" }),
            "polar-fails" => () => StubOpenWearables.Json(HttpStatusCode.BadGateway, new { detail = "Token exchange failed" }),
            "no-answer" => StubOpenWearables.Throw,
            _ => () => throw new InvalidOperationException("A refusal is not handed over"),
        };

        var back = await browser.Get(failure == "refused"
            ? $"/profile/polar/return?error=access_denied&state={state}"
            : $"/profile/polar/return?code=c&state={state}");

        var outcome = failure == "refused" ? "refused" : "failed";
        Assert.Equal($"/profile?polar={outcome}", back.Headers.Location!.OriginalString);
        Assert.Null((await Athlete()).PolarConnectedAt);
        var profile = await Page(browser, back.Headers.Location!.OriginalString);
        Assert.Equal(
            failure == "refused" ? "Polar n'est pas connecté. Rien n'a changé dans Chalker." : "Polar n'a pas pu être connecté. Rien n'a changé dans Chalker. Réessaie.",
            Alert(profile, ".alert[role]"));
        Assert.Empty(profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("stub-state-forged")]
    public async Task A_return_whose_state_is_not_the_one_given_connects_nothing_and_sends_nothing(string state)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        _wearables.Clear();

        var back = await browser.Get($"/profile/polar/return?code=c&state={state}");

        Assert.Equal("/profile?polar=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
        Assert.Null((await Athlete()).PolarConnectedAt);
    }

    [Fact]
    public async Task The_state_given_for_Withings_connects_nothing_for_Polar()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser, "withings");
        var withingsState = _wearables.States.Single();
        _wearables.Clear();

        var back = await browser.Get($"/profile/polar/return?code=c&state={withingsState}");

        Assert.Equal("/profile?polar=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
        Assert.Null((await Athlete()).PolarConnectedAt);
    }

    [Fact]
    public async Task The_cookie_of_one_athlete_connects_nothing_for_another()
    {
        var a = _app.CreateBrowser();
        await _app.SignIn(a, StubUser.Member("athlete-a", "Athlete A"));
        var leaving = await Connect(a);
        var state = _wearables.States.Single();
        var cookie = leaving.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-chalker-polar=", StringComparison.Ordinal)).Split(';')[0];
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        await Connect(b);
        _wearables.Clear();

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/profile/polar/return?code=c&state={state}", UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        var back = await b.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("/profile?polar=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
        Assert.Null((await Athlete("athlete-b")).PolarConnectedAt);
    }

    [Fact]
    public async Task Disconnecting_Polar_deletes_its_data_and_tokens_says_how_to_withdraw_the_access_and_keeps_Withings()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser, "withings");
        await browser.Get($"/profile/withings/return?code=c&state={_wearables.States.Last()}");
        var user = await Connected(browser);
        _wearables.Connections[user] = ("active", null);
        _wearables.PolarConnections[user] = ("active", null);
        var question = await Page(browser, "/profile/polar/disconnect");
        Assert.Equal("Déconnecter Polar\u202f?", question.QuerySelector("h1")!.TextContent);
        Assert.Equal(
            ["Tes entraînements et tes nuits n'arriveront plus dans Chalker. Ceux déjà reçus y restent.", "Chalker retire aussi son accès chez Polar. Si Chalker y apparaît encore, retire-le dans les paramètres de ton compte Polar Flow."],
            question.QuerySelectorAll(".alert-warn p").Select(p => p.TextContent));
        _wearables.Clear();

        var done = await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));

        Assert.Equal("/profile?polar=disconnected", done.Headers.Location!.OriginalString);
        Assert.Single(_wearables.Requests, r => r.Method == HttpMethod.Delete);
        Assert.Contains(_wearables.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery == $"/api/v1/users/{user}/connections/polar/data");
        var athlete = await Athlete();
        Assert.Null(athlete.PolarConnectedAt);
        Assert.NotNull(athlete.WithingsConnectedAt);
        Assert.Equal(user, athlete.WearablesUserId);
        Assert.Equal(("active", (DateTimeOffset?)null), _wearables.Connections[user]);
        var profile = await Page(browser, done.Headers.Location!.OriginalString);
        Assert.Equal("Polar est déconnecté. Tes entraînements et tes nuits déjà reçus restent dans Chalker. Chalker a aussi retiré son accès chez Polar\u00a0: tu peux le vérifier dans les paramètres de ton compte Polar Flow.", Alert(profile, ".alert-success"));
        Assert.Equal(["Withings"], profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row-title").Select(t => t.TextContent));
    }

    [Fact]
    public async Task When_Open_Wearables_cannot_disconnect_Polar_nothing_changes_and_the_question_comes_back()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connected(browser);
        _wearables.Faults["DELETE /api/v1/users/"] = () => new HttpResponseMessage(HttpStatusCode.BadGateway);

        var answer = await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("Polar n'a pas été déconnecté. Réessaie dans quelques minutes.", Alert(await answer.ReadHtml(), ".alert-error[role=alert]"));
        Assert.NotNull((await Athlete()).PolarConnectedAt);
    }

    [Fact]
    public async Task The_reset_deletes_the_Open_Wearables_user_Polar_included()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.PolarConnections[user] = ("active", null);
        Assert.Contains("Tes applis connectées et ce qu'elles ont collecté", (await Page(browser, "/profile/reset")).QuerySelectorAll("#reset-what li").Select(l => l.TextContent));
        _wearables.Clear();

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Contains(_wearables.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery == $"/api/v1/users/{user}");
        Assert.False(_wearables.PolarConnections.ContainsKey(user));
    }

    [Fact]
    public async Task No_athlete_reaches_the_Polar_connection_of_another()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var userA = await Connected(a, "athlete-a");
        _wearables.PolarConnections[userA] = ("active", null);
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        _wearables.Clear();

        Assert.Empty((await Page(b, "/profile")).QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
        await Connect(b, "polar", ("user_id", userA.ToString()), ("WearablesUserId", userA.ToString()));
        await b.Get($"/profile/polar/return?code=c&state={_wearables.States.Last()}&user_id={userA}");
        await b.Post("/profile/polar/disconnect", await b.AntiforgeryToken("/profile/polar/disconnect"), ("user_id", userA.ToString()));
        await b.Post("/profile/reset", await b.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"), ("user_id", userA.ToString()));

        Assert.NotEmpty(_wearables.Requests);
        Assert.All(_wearables.Requests, r => Assert.DoesNotContain(userA.ToString(), r.PathAndQuery + r.Body, StringComparison.Ordinal));
        Assert.Equal(("active", (DateTimeOffset?)null), _wearables.PolarConnections[userA]);
        Assert.NotNull((await Athlete("athlete-a")).PolarConnectedAt);
    }

    [Fact]
    public async Task The_code_and_the_state_are_never_logged()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        const string code = "secret-polar-code-4242";

        await browser.Get($"/profile/polar/return?code={code}&state={state}");

        var logs = _app.Logs.Lines.ToList();
        Assert.Contains(logs, l => l.Contains("connected Polar", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(code, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(state, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(StubOpenWearables.Key, StringComparison.Ordinal));
    }

    [Fact]
    public async Task No_Polar_data_is_read_an_athlete_with_Polar_alone_gets_no_sync()
    {
        await Connected(await _app.SignedInBrowser(StubUser.Member()));
        _wearables.Clear();

        await _app.Services.GetRequiredService<WithingsSync>().ReadAll(TestContext.Current.CancellationToken);

        Assert.Empty(_wearables.Requests);
    }

    private async Task<Guid> Connected(HttpClient browser, string subject = "athlete-a")
    {
        await Connect(browser);
        var back = await browser.Get($"/profile/polar/return?code=the-code&state={_wearables.States.Last()}");
        Assert.Equal("/profile?polar=connected", back.Headers.Location!.OriginalString);
        return (await Athlete(subject)).WearablesUserId!.Value;
    }

    private static async Task<HttpResponseMessage> Connect(HttpClient browser, string app = "polar", params (string, string)[] fields) =>
        await browser.Post($"/profile/{app}/connect", await browser.AntiforgeryToken($"/profile/{app}/connect"), fields);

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

    private static string Alert(IHtmlDocument page, string selector) => page.QuerySelector(selector)!.TextContent.Trim();
}
