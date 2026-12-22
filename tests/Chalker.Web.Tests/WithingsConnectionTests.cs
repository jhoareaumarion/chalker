using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #832, ADR 0058: connect and disconnect Withings, through a stub of Open Wearables.
public class WithingsConnectionTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Return = "https://chalker.test/profile/withings/return";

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
    public async Task With_no_app_connected_Profil_says_so_and_leads_to_the_catalogue()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/profile");

        var section = page.QuerySelector("section[aria-labelledby=h-connections]")!;
        Assert.Equal("Applis et appareils", section.QuerySelector("h2")!.TextContent);
        Assert.Empty(section.QuerySelectorAll(".row"));
        Assert.Equal("Aucune appli connectée.", section.QuerySelector(".card p")!.TextContent);
        var link = section.QuerySelector(".card a")!;
        Assert.Equal(("/profile/apps", "Connecter une appli ou un appareil"), (link.GetAttribute("href"), link.TextContent));
        Assert.Equal("/profile/apps", section.QuerySelector(".section-head > a.btn-icon")!.GetAttribute("href"));
        // Between « Taille et poids » and what follows, as in the mockup.
        Assert.Equal("h-body", section.PreviousElementSibling!.GetAttribute("aria-labelledby"));
        // Nothing is asked of Open Wearables for an athlete who has no user there.
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task Connecting_creates_a_user_without_name_asks_for_the_consent_and_comes_back_connected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var connect = await Page(browser, "/profile/withings/connect");
        Assert.Equal("Connecter Withings", connect.QuerySelector("h1")!.TextContent);
        Assert.Equal("Ce que Chalker fait de tes données", connect.QuerySelector("form a.text-link[href='/privacy']")!.TextContent);
        Assert.Equal(["ton poids", "ta masse grasse et ta masse musculaire, si ta balance les estime"], connect.QuerySelectorAll("ul.bullets li").Select(l => l.TextContent));

        var leaving = await Connect(browser);

        Assert.Equal(HttpStatusCode.Redirect, leaving.StatusCode);
        var state = _wearables.States.Single();
        Assert.Equal(StubOpenWearables.Consent + state, leaving.Headers.Location!.AbsoluteUri);
        var user = _wearables.Users.Single();
        Assert.Collection(
            _wearables.Requests,
            r => Assert.Equal((HttpMethod.Post, "/api/v1/users", "{}"), (r.Method, r.PathAndQuery, r.Body)),
            r => Assert.Equal($"/api/v1/oauth/withings/authorize?user_id={user}&redirect_uri={Uri.EscapeDataString(Return)}", r.PathAndQuery));
        Assert.All(_wearables.Requests, r => Assert.Equal(StubOpenWearables.Key, r.Key));
        Assert.Equal(user, (await Athlete()).WearablesUserId);

        var cookie = leaving.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-chalker-withings=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("path=/", cookie, StringComparison.Ordinal);
        Assert.Contains("secure", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=lax", cookie, StringComparison.Ordinal);
        Assert.Contains("max-age=900", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain(state, cookie, StringComparison.OrdinalIgnoreCase);

        _wearables.Clear();
        var back = await browser.Get($"/profile/withings/return?code=the-code&state={state}");

        Assert.Equal("/profile?withings=connected", back.Headers.Location!.OriginalString);
        var handedOver = Assert.Single(_wearables.Requests);
        Assert.Equal($"/api/v1/oauth/withings/callback?code=the-code&state={state}", handedOver.PathAndQuery);
        Assert.NotNull((await Athlete()).WithingsConnectedAt);

        _wearables.Connections[user] = ("active", null);
        var profile = await Page(browser, "/profile?withings=connected");
        Assert.Equal("Withings est connecté. Tes pesées vont arriver, y compris les plus anciennes.", Alert(profile, ".alert-success[role=status]"));
        Assert.Equal(("Withings", "Synchro à venir", "Déconnecter Withings"), Row(profile));
        var icon = profile.QuerySelector("section[aria-labelledby=h-connections] .row > img.app-icon")!;
        Assert.Equal("", icon.GetAttribute("alt"));
        Assert.StartsWith("/assets/withings.png?v=", icon.GetAttribute("src"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(icon.GetAttribute("src")!)).StatusCode);

        // A second connection keeps the user: creating one is not idempotent.
        _wearables.Clear();
        await Connect(browser);
        Assert.Single(_wearables.Users);
        Assert.DoesNotContain(_wearables.Requests, r => r.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task A_refusal_comes_back_to_Profil_which_says_so_and_nothing_is_sent_or_stored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        _wearables.Clear();

        var back = await browser.Get($"/profile/withings/return?error=access_denied&state={state}");

        Assert.Equal("/profile?withings=refused", back.Headers.Location!.OriginalString);
        Assert.Null((await Athlete()).WithingsConnectedAt);
        var profile = await Page(browser, back.Headers.Location!.OriginalString);
        Assert.Equal("Withings n'est pas connecté. Rien n'a changé dans Chalker.", Alert(profile, ".alert[role=status]"));
        Assert.Empty(profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
        Assert.DoesNotContain(_wearables.Requests, r => r.PathAndQuery.Contains("callback", StringComparison.Ordinal));
    }

    public static TheoryData<string> Failures => ["400", "401", "429", "500", "error-page", "elsewhere", "no-answer"];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Any_answer_but_a_redirect_to_Chalker_is_a_failure_and_nothing_is_stored(string failure)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        var state = _wearables.States.Single();
        _wearables.Faults["/api/v1/oauth/withings/callback"] = failure switch
        {
            "error-page" => () => StubOpenWearables.Redirect("/api/v1/oauth/error?message=Missing+OAuth+parameters"),
            "elsewhere" => () => StubOpenWearables.Redirect("https://evil.example/profile/withings/return"),
            "no-answer" => StubOpenWearables.Throw,
            _ => () => failure == "500"
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("Internal Server Error") }
                : StubOpenWearables.Json((HttpStatusCode)int.Parse(failure, System.Globalization.CultureInfo.InvariantCulture), new { detail = "Token exchange failed" }),
        };

        var back = await browser.Get($"/profile/withings/return?code=expired&state={state}");

        Assert.Equal("/profile?withings=failed", back.Headers.Location!.OriginalString);
        Assert.Null((await Athlete()).WithingsConnectedAt);
        var profile = await Page(browser, back.Headers.Location!.OriginalString);
        Assert.Equal("Withings n'a pas pu être connecté. Rien n'a changé dans Chalker. Réessaie.", Alert(profile, ".alert-error[role=alert]"));
        Assert.Empty(profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
    }

    [Fact]
    public async Task A_failure_that_Open_Wearables_says_is_connected_after_all_shows_connected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        _wearables.Connections[_wearables.Users.Single()] = ("active", null);

        var profile = await Page(browser, "/profile?withings=failed");

        Assert.Equal("Withings est connecté. Tes pesées vont arriver, y compris les plus anciennes.", Alert(profile, ".alert-success[role=status]"));
        Assert.Null(profile.QuerySelector(".alert-error:not([hidden])"));
    }

    [Fact]
    public async Task Profil_shows_the_state_of_Open_Wearables_whatever_the_address()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var forged = await Page(browser, "/profile?withings=connected");

        Assert.Empty(forged.QuerySelectorAll(".alert[role]:not([hidden])"));
        Assert.Empty(forged.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
        Assert.Null((await Athlete()).WithingsConnectedAt);
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("")]
    public async Task A_return_whose_state_is_not_the_one_given_connects_nothing_and_sends_nothing(string state)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connect(browser);
        _wearables.Clear();

        var back = await browser.Get($"/profile/withings/return?code=the-code&state={state}");

        Assert.Equal("/profile?withings=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
        Assert.Null((await Athlete()).WithingsConnectedAt);
        // The state is used once: the right one is now refused too.
        var again = await browser.Get($"/profile/withings/return?code=the-code&state={_wearables.States.Single()}");
        Assert.Equal("/profile?withings=failed", again.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task A_return_without_the_cookie_connects_nothing_and_sends_nothing()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        await Connect(a);
        var state = _wearables.States.Single();
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        _wearables.Clear();

        // Athlete B accepts a link that A was given: B's browser has no cookie for it.
        var back = await b.Get($"/profile/withings/return?code=the-code&state={state}");

        Assert.Equal("/profile?withings=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task The_cookie_of_one_athlete_connects_nothing_for_another()
    {
        var a = _app.CreateBrowser();
        await _app.SignIn(a, StubUser.Member("athlete-a", "Athlete A"));
        var leaving = await Connect(a);
        var cookie = leaving.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-chalker-withings=", StringComparison.Ordinal)).Split(';')[0];
        var state = _wearables.States.Single();
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        await Connect(b);
        _wearables.Clear();

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/profile/withings/return?code=the-code&state={state}", UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        var back = await b.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("/profile?withings=failed", back.Headers.Location!.OriginalString);
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task When_Open_Wearables_does_not_give_the_address_the_page_says_so_and_the_user_is_kept()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        _wearables.Faults["GET /api/v1/oauth/withings/authorize"] = StubOpenWearables.Throw;

        var answer = await Connect(browser);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var page = await answer.ReadHtml();
        Assert.Equal("La connexion n'a pas pu démarrer. Réessaie dans quelques minutes.", Alert(page, ".alert-error[role=alert]"));
        Assert.Equal(_wearables.Users.Single(), (await Athlete()).WearablesUserId);
        Assert.DoesNotContain(answer.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [], c => c.StartsWith("__Host-chalker-withings=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Without_an_answer_to_create_the_user_nothing_is_stored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        _wearables.Faults["POST /api/v1/users"] = () => StubOpenWearables.Json(HttpStatusCode.InternalServerError, new { detail = "boom" });

        var answer = await Connect(browser);

        Assert.Equal("La connexion n'a pas pu démarrer. Réessaie dans quelques minutes.", Alert(await answer.ReadHtml(), ".alert-error"));
        Assert.Null((await Athlete()).WearablesUserId);
    }

    [Fact]
    public async Task A_connected_app_is_one_row_with_its_last_sync_in_the_time_zone_of_the_athlete()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.Connections[user] = ("active", new DateTimeOffset(2026, 12, 4, 7, 15, 0, TimeSpan.Zero));

        var profile = await Page(browser, "/profile");

        Assert.Equal(("Withings", "Synchro 4 déc.", "Déconnecter Withings"), Row(profile));
        var disconnect = profile.QuerySelector("section[aria-labelledby=h-connections] .row-end a.btn-danger.btn-icon")!;
        Assert.Equal("/profile/withings/disconnect", disconnect.GetAttribute("href"));
        Assert.NotNull(disconnect.QuerySelector("use[href$='#i-x']"));
        Assert.Empty(profile.QuerySelectorAll("section[aria-labelledby=h-connections] a.row"));

        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set time_zone = 'America/New_York'"));
        Assert.Equal("Synchro 4 déc.", Row(await Page(browser, "/profile")).Value);

        _wearables.Connections[user] = ("active", null);
        Assert.Equal("Synchro à venir", Row(await Page(browser, "/profile")).Value);
    }

    [Fact]
    public async Task A_lost_access_stays_listed_with_a_way_to_reconnect_and_the_disconnect_icon()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.Connections[user] = ("revoked", new DateTimeOffset(2026, 11, 20, 6, 15, 0, TimeSpan.Zero));

        var profile = await Page(browser, "/profile");

        var row = profile.QuerySelector("section[aria-labelledby=h-connections] .row")!;
        Assert.Equal("Connexion perdue", row.QuerySelector(".tag.tag-modified")!.TextContent.Trim());
        var reconnect = row.QuerySelector(".muted a")!;
        Assert.Equal(("/profile/withings/connect", "Reconnecter", "Reconnecter Withings"), (reconnect.GetAttribute("href"), reconnect.TextContent, reconnect.GetAttribute("aria-label")));
        Assert.Equal("Déconnecter Withings", row.QuerySelector(".row-end a.btn-danger")!.GetAttribute("aria-label"));
        Assert.Empty(profile.QuerySelectorAll(".alert[role]:not([hidden])"));
    }

    [Fact]
    public async Task The_disconnect_dialog_is_there_with_the_same_words_as_the_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        _wearables.Connections[await Connected(browser)] = ("active", null);

        var profile = await Page(browser, "/profile");

        var dialog = profile.QuerySelector("dialog.dialog[data-disconnect-dialog=withings]")!;
        Assert.Equal("disconnect-withings-h", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("withings", profile.QuerySelector("[data-disconnect-open]")!.GetAttribute("data-disconnect-open"));
        Assert.Equal("Déconnecter Withings\u202f?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Equal(["Tes pesées n'arriveront plus dans Chalker. Celles déjà reçues y restent.", "L'accès donné à Chalker se retire ensuite dans ton compte Withings."], dialog.QuerySelectorAll("form > p").Select(p => p.TextContent));
        var form = dialog.QuerySelector("form")!;
        Assert.Equal(("/profile/withings/disconnect", "post"), (form.GetAttribute("action"), form.GetAttribute("method")));
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Annuler", form.QuerySelector("button[type=button]")!.TextContent);
        Assert.Equal("Déconnecter", form.QuerySelector("button.btn-danger-solid[type=submit]")!.TextContent);
        Assert.True(form.QuerySelector("[data-disconnect-error]")!.HasAttribute("hidden"));
        // The page is the way without script, from the same icon.
        Assert.Equal("Déconnecter Withings\u202f?", (await Page(browser, "/profile/withings/disconnect")).QuerySelector("h1")!.TextContent);
    }

    [Fact]
    public async Task The_detail_page_is_gone_its_address_lands_on_Profil_and_no_page_links_to_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.Connections[user] = ("revoked", null);

        Assert.Equal("/profile", (await browser.Get("/profile/withings")).Headers.Location!.OriginalString);
        foreach (var path in new[] { "/profile", "/profile/apps", "/profile/withings/connect", "/profile/withings/disconnect" })
        {
            var page = await Page(browser, path);
            Assert.DoesNotContain(page.QuerySelectorAll("a[href]"), a => a.GetAttribute("href") == "/profile/withings");
        }
    }

    [Fact]
    public async Task A_user_attached_by_the_operator_and_connected_in_the_portal_is_seen_connected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = Guid.NewGuid();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}"));
        _wearables.Connections[user] = ("active", null);

        Assert.Equal("Synchro à venir", Row(await Page(browser, "/profile")).Value);
        Assert.NotNull((await Athlete()).WithingsConnectedAt);
    }

    [Fact]
    public async Task When_Open_Wearables_does_not_answer_Profil_opens_and_says_nothing_wrong()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connected(browser);
        _wearables.Faults["GET /api/v1/users/"] = StubOpenWearables.Throw;

        var profile = await Page(browser, "/profile");

        Assert.Empty(profile.QuerySelectorAll(".alert[role]:not([hidden])"));
        Assert.Equal(("Withings", "Connecté", "Déconnecter Withings"), Row(profile));

        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_connected_at = null"));
        Assert.Empty((await Page(browser, "/profile")).QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
    }

    [Fact]
    public async Task Disconnecting_deletes_the_Withings_data_keeps_the_user_and_does_not_ask_to_connect_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        _wearables.Connections[user] = ("active", null);
        var now = _app.Time.GetUtcNow();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_history_asked_at = {now}, withings_history_read_at = {now}"));
        var question = await Page(browser, "/profile/withings/disconnect");
        Assert.Equal("Déconnecter Withings\u202f?", question.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Tes pesées n'arriveront plus dans Chalker. Celles déjà reçues y restent.", "L'accès donné à Chalker se retire ensuite dans ton compte Withings."], question.QuerySelectorAll(".alert-warn p").Select(p => p.TextContent));
        _wearables.Clear();

        var done = await browser.Post("/profile/withings/disconnect", await browser.AntiforgeryToken("/profile/withings/disconnect"));

        Assert.Equal("/profile?withings=disconnected", done.Headers.Location!.OriginalString);
        Assert.Contains(_wearables.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery == $"/api/v1/users/{user}/connections/withings/data");
        Assert.DoesNotContain(_wearables.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery == $"/api/v1/users/{user}");
        var athlete = await Athlete();
        Assert.Null(athlete.WithingsConnectedAt);
        // A new connection brings the whole history again (#889).
        Assert.Equal(((DateTimeOffset?)null, (DateTimeOffset?)null), (athlete.WithingsHistoryAskedAt, athlete.WithingsHistoryReadAt));
        Assert.Equal(user, athlete.WearablesUserId);
        var profile = await Page(browser, done.Headers.Location!.OriginalString);
        Assert.Equal("Withings est déconnecté. Tes mesures déjà reçues restent dans Chalker. Pour retirer l'accès donné à Chalker, va dans ton compte Withings.", Alert(profile, ".alert-success"));
        // Revoked in Open Wearables, but on purpose: Profil offers « Connecter », not « Connexion perdue ».
        Assert.Empty(profile.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
    }

    [Fact]
    public async Task When_Open_Wearables_cannot_disconnect_nothing_changes_and_the_question_comes_back()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connected(browser);
        _wearables.Faults["DELETE /api/v1/users/"] = () => new HttpResponseMessage(HttpStatusCode.BadGateway);

        var answer = await browser.Post("/profile/withings/disconnect", await browser.AntiforgeryToken("/profile/withings/disconnect"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("Withings n'a pas été déconnecté. Réessaie dans quelques minutes.", Alert(await answer.ReadHtml(), ".alert-error[role=alert]"));
        Assert.NotNull((await Athlete()).WithingsConnectedAt);
    }

    [Fact]
    public async Task A_404_from_Open_Wearables_on_disconnecting_counts_as_done()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connected(browser);

        var done = await browser.Post("/profile/withings/disconnect", await browser.AntiforgeryToken("/profile/withings/disconnect"));

        Assert.Equal("/profile?withings=disconnected", done.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_reset_deletes_the_user_in_Open_Wearables_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected(browser);
        Assert.Contains("Tes applis connectées et ce qu'elles ont collecté", (await Page(browser, "/profile/reset")).QuerySelectorAll("#reset-what li").Select(l => l.TextContent));
        _wearables.Clear();

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal((HttpMethod.Delete, $"/api/v1/users/{user}"), (_wearables.Requests.Single().Method, _wearables.Requests.Single().PathAndQuery));
        Assert.Equal(0, await Query(db => db.Athletes.CountAsync()));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task When_Open_Wearables_cannot_delete_the_user_nothing_is_reset_and_the_page_says_so(HttpStatusCode status)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Connected(browser);
        await browser.Post("/profile/weight/new", await browser.AntiforgeryToken("/profile/weight/new"), ("Weight", "75"), ("Date", DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
        _wearables.Faults["DELETE /api/v1/users/"] = () => new HttpResponseMessage(status);

        var answer = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var page = await answer.ReadHtml();
        Assert.Equal("Ton compte n'a pas été réinitialisé, et rien n'a été effacé. Les données de tes applis connectées n'ont pas pu être supprimées. Réessaie dans quelques minutes.", Alert(page, ".alert-error[role=alert]"));
        Assert.Null(page.QuerySelector("#reset-word")!.GetAttribute("value"));
        Assert.Equal(1, await Query(db => db.Athletes.CountAsync()));
        Assert.Equal(1, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task The_reset_of_an_athlete_without_a_user_asks_nothing_of_Open_Wearables()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.DoesNotContain("Tes applis connectées et ce qu'elles ont collecté", (await Page(browser, "/profile")).QuerySelector("#reset-what")!.TextContent, StringComparison.Ordinal);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task No_athlete_reaches_the_Open_Wearables_user_of_another()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var userA = await Connected(a, "athlete-a");
        _wearables.Connections[userA] = ("active", null);
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        _wearables.Clear();

        // Everything B can do with Withings, including with A's identifier in the request.
        var profileB = await Page(b, "/profile");
        Assert.Empty(profileB.QuerySelectorAll("section[aria-labelledby=h-connections] .row"));
        await b.Get($"/profile/withings?user_id={userA}");
        await Connect(b, ("user_id", userA.ToString()), ("WearablesUserId", userA.ToString()));
        var stateB = _wearables.States.Last();
        await b.Get($"/profile/withings/return?code=c&state={stateB}&user_id={userA}");
        await b.Post("/profile/withings/disconnect", await b.AntiforgeryToken("/profile/withings/disconnect"), ("user_id", userA.ToString()));
        await b.Post("/profile/reset", await b.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"), ("user_id", userA.ToString()));

        var userB = _wearables.Users.Last();
        Assert.NotEqual(userA, userB);
        Assert.NotEmpty(_wearables.Requests);
        Assert.All(_wearables.Requests, r => Assert.DoesNotContain(userA.ToString(), r.PathAndQuery + r.Body, StringComparison.Ordinal));
        Assert.Equal(("active", (DateTimeOffset?)null), _wearables.Connections[userA]);
        Assert.Equal(userA, (await Athlete("athlete-a")).WearablesUserId);
        Assert.NotNull((await Athlete("athlete-a")).WithingsConnectedAt);
    }

    [Fact]
    public async Task The_key_the_code_and_the_state_are_never_logged_nor_sent_to_the_browser()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var pages = new List<string>();
        var leaving = await Connect(browser);
        var state = _wearables.States.Single();
        const string code = "secret-withings-code-4242";
        var back = await browser.Get($"/profile/withings/return?code={code}&state={state}");
        _wearables.Connections[_wearables.Users.Single()] = ("active", DateTimeOffset.UtcNow);
        foreach (var path in new[] { back.Headers.Location!.OriginalString, "/profile", "/profile/withings/connect", "/profile/withings/disconnect", "/profile/reset" })
        {
            pages.Add(await (await browser.Get(path)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        var answers = pages.Append(string.Join("\n", leaving.Headers.Select(h => string.Join(",", h.Value)))).ToList();
        Assert.All(answers, a => Assert.DoesNotContain(StubOpenWearables.Key, a, StringComparison.Ordinal));
        var logs = _app.Logs.Lines.ToList();
        Assert.Contains(logs, l => l.Contains("GET /profile/{app:regex(^(withings|polar|garmin)$)}/return answered 302", StringComparison.Ordinal));
        Assert.Contains(logs, l => l.Contains("connected Withings", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(StubOpenWearables.Key, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(code, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(state, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("callback", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_consent_page_of_Withings_is_allowed_as_a_form_action()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var csp = string.Join(",", (await browser.Get("/profile/withings/connect")).Headers.GetValues("Content-Security-Policy"));

        Assert.Contains("form-action 'self' https://idp.test https://account.withings.com https://flow.polar.com https://auth.polar.com", csp, StringComparison.Ordinal);
    }

    [Fact]
    public void Half_a_configuration_is_refused()
    {
        foreach (var (url, key) in new[] { ("http://ow.test", ""), ("", "k"), ("ftp://ow.test", "k") })
        {
            var reader = new SettingsReader(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Chalker:Wearables:BaseUrl"] = url,
                ["Chalker:Wearables:ApiKey"] = key,
            }).Build());

            Assert.Null(reader.Wearables());
            Assert.Throws<SettingsException>(reader.ThrowIfInvalid);
        }
    }

    private async Task<Guid> Connected(HttpClient browser, string subject = "athlete-a")
    {
        await Connect(browser);
        var state = _wearables.States.Last();
        var back = await browser.Get($"/profile/withings/return?code=the-code&state={state}");
        Assert.Equal("/profile?withings=connected", back.Headers.Location!.OriginalString);
        return (await Athlete(subject)).WearablesUserId!.Value;
    }

    private static async Task<HttpResponseMessage> Connect(HttpClient browser, params (string, string)[] fields) =>
        await browser.Post("/profile/withings/connect", await browser.AntiforgeryToken("/profile/withings/connect"), fields);

    private Task<Domain.Athlete> Athlete(string subject = "athlete-a") =>
        Query(db => db.Athletes.AsNoTracking().SingleAsync(a => a.Subject == subject));

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static string Alert(IHtmlDocument page, string selector) => page.QuerySelector(selector)!.TextContent.Trim();

    private static (string Title, string Value, string Disconnect) Row(IHtmlDocument page)
    {
        var row = page.QuerySelector("section[aria-labelledby=h-connections] .row")!;
        return (row.QuerySelector(".row-title")!.TextContent, row.QuerySelector(".muted")!.TextContent.Trim(), row.QuerySelector(".row-end a")!.GetAttribute("aria-label")!);
    }
}

// #832: without Chalker__Wearables__*, nothing names Withings and its addresses answer 404.
public class WithingsNotConfiguredTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task No_page_mentions_Withings_and_its_addresses_answer_404()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        foreach (var path in new[] { "/profile", "/profile/reset", "/profile/weight/new", "/" })
        {
            var html = await (await browser.Get(path)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("Withings", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Applis et appareils", html, StringComparison.Ordinal);
        }

        var token = await browser.AntiforgeryToken("/profile");
        foreach (var path in new[] { "/profile/withings/connect", "/profile/withings/return?code=c&state=s", "/profile/withings/disconnect" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.Get(path)).StatusCode);
        }

        foreach (var path in new[] { "/profile/withings/connect", "/profile/withings/disconnect" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.Post(path, token)).StatusCode);
        }

        Assert.DoesNotContain("withings", string.Join(",", (await browser.Get("/profile")).Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
    }
}
