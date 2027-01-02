using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1139, ADR 0066 section 5: once an athlete has switched to the app, or from the date agreed with them, the site is read only.
public partial class ReadOnlySiteTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Switched = "switched_at = '2027-01-12T18:21:00Z', switch_backup_id = gen_random_uuid(), deletion_from = '2027-02-11'";
    private const string ByDate = "read_only_from = '2027-01-05'";
    private const string Deleted = Switched + ", site_deleted_at = '2027-01-13T09:00:00Z'";
    private const string Never = "switched_at = '2027-01-12T18:21:00Z'";

    /// <summary>What an athlete who has not switched keeps after the agreed date (screen 14c).</summary>
    private static readonly string[] OwnData = ["profile/reset", "profile/{app:regex(^(withings|polar|garmin)$)}/disconnect"];

    /// <summary>What answers whatever became of the logbook. Only the first one is a change.</summary>
    private static readonly string[] AlwaysOpen =
        ["signout", "error/access-denied", "error/signin-unavailable", "error/{status:int:range(400,599)}", "in-the-app", "offline", "offline/pages", "outbox", "outbox/session", "privacy", "profile/reset/done", "start/app"];

    /// <summary>
    /// The addresses of the app that are not a reading: what each one changes. None is the logbook of the site, so an athlete
    /// calls them all after a switch. A new address that would change it is refused by the save.
    /// </summary>
    private static readonly Dictionary<string, string> ApiChanges = new()
    {
        ["POST /api/v1/backups"] = "a backup of the phone",
        ["DELETE /api/v1/backups/{id:guid}"] = "a backup of the phone",
        ["POST /api/v1/apps/{brand}/sign-in"] = "nothing: the relay",
        ["POST /api/v1/apps/{brand}/token"] = "nothing: the relay",
        ["POST /api/v1/apps/withings/renewal"] = "nothing: the relay",
        ["POST /api/v1/reports"] = "nothing: an issue at GitHub",
        ["POST /api/v1/movements"] = "nothing: an issue at GitHub",
        ["POST /api/v1/switch"] = "where the logbook is",
        ["POST /api/v1/athlete"] = "nothing for an athlete: it creates one for a member who has none",
    };

    private readonly string _volume = Directory.CreateTempSubdirectory("chalker-read-only-").FullName;
    private readonly StubOpenWearables _wearables = new();
    private readonly StubBrands _brands = new();
    private readonly GitHubStub _github = new();
    private readonly ChalkerFactory _app = new(postgres);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Auth:SessionLifetime"] = "400.00:00:00";
        _app.Settings["Chalker:Api:Audience"] = "chalker-api";
        _app.Settings["Chalker:Backups:Path"] = _volume;
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Settings["Chalker:Apps:Polar:ClientId"] = StubBrands.PolarId;
        _app.Settings["Chalker:Apps:Polar:ClientSecret"] = StubBrands.PolarSecret;
        _app.Settings["Chalker:Apps:Withings:ClientId"] = StubBrands.WithingsId;
        _app.Settings["Chalker:Apps:Withings:ClientSecret"] = StubBrands.WithingsSecret;
        _app.Wearables = _wearables;
        _app.Brands = _brands;
        _app.Settings["Chalker:BugReport:Token"] = "made-up-token";
        _app.GitHub = _github;
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 14, 9, 0, 0, TimeSpan.Zero));
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
        _brands.Dispose();
        _github.Dispose();
        Directory.Delete(_volume, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void What_stays_open_was_decided()
    {
        var pages = Pages().ToList();

        Assert.Equal(OwnData.Order(), pages.Where(p => p.Metadata.GetMetadata<ChangesAttribute>()?.Change == SiteChange.OwnData).Select(Route).Order());
        Assert.Equal(AlwaysOpen.Order(), pages.Where(p => p.Metadata.GetMetadata<AlwaysOpenAttribute>() is not null).Select(Route).Order());
    }

    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    [InlineData(Deleted)]
    [InlineData(Never)]
    public async Task Every_address_refuses_every_change_and_nothing_moves(string state)
    {
        var browser = await Filled();
        var token = await browser.AntiforgeryToken("/profile");
        var paths = await Paths();
        await Set(state);
        var before = await Digest();

        foreach (var page in Pages())
        {
            var route = Route(page);
            if (AlwaysOpen.Contains(route) || (state == ByDate && OwnData.Contains(route)))
            {
                continue;
            }

            foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
            {
                using var request = new HttpRequestMessage(method, new Uri(paths(route), UriKind.Relative));
                request.Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token)]);
                using var answer = await browser.SendAsync(request, Cancel);
                Assert.True(answer.StatusCode == HttpStatusCode.UnprocessableEntity, $"{method} {route} answered {(int)answer.StatusCode}");
                Assert.True(answer.Headers.Contains(ReadOnlySite.Header), $"{method} {route} does not say why");
            }
        }

        Assert.Equal(before, await Digest());
    }

    // The forms that the pages of before the switch still show, each with what would have been saved.
    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    public async Task What_an_open_page_still_sends_is_refused_with_the_reason(string state)
    {
        var browser = await Filled();
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Lift();
        await Set(state);
        var before = await Digest();

        var session = await browser.Post("/sessions/new", token, ("Date", "2027-01-13"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Gainage"));
        var record = await browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "101"), ("Date", "2027-01-13"));
        var sex = await browser.Post("/profile?handler=Sex", token, ("Sex", "women"));

        Assert.All([session, record, sex], a => Assert.Equal(HttpStatusCode.UnprocessableEntity, a.StatusCode));
        Assert.Equal(before, await Digest());
        var page = await session.ReadHtml();
        Assert.NotNull(page.QuerySelector("[data-read-only-bar]"));
        Assert.Equal(
            state == ByDate
                ? ("La séance n’est pas enregistrée", "Le site est en lecture seule depuis le 5 janv. 2027. Note-la dans l’appli.")
                : ("La séance n’est pas enregistrée", "Ton carnet est dans l’appli depuis le 12 janv. 2027. Note-la là-bas."),
            Refusal(page));
        Assert.Equal(
            state == ByDate
                ? ("Rien n’est enregistré", "Le site est en lecture seule depuis le 5 janv. 2027. Fais ce changement dans l’appli.")
                : ("Rien n’est enregistré", "Ton carnet est dans l’appli depuis le 12 janv. 2027. Fais ce changement là-bas."),
            Refusal(await record.ReadHtml()));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("Gainage", StringComparison.Ordinal) || l.Contains("Test Athlete", StringComparison.Ordinal));
    }

    // The outbox shows the .error-msg of what the site refused, and keeps the entry (screen 13e).
    [Theory]
    [InlineData(Switched, "Ton carnet est dans l’appli. Note cette séance là-bas, puis supprime-la d’ici.")]
    [InlineData(ByDate, "Le site est en lecture seule. Note cette séance dans l’appli, puis supprime-la d’ici.")]
    public async Task An_entry_that_waited_on_the_phone_is_refused_with_what_to_do(string state, string text)
    {
        var browser = await Filled();
        var token = await browser.AntiforgeryToken("/profile");
        await Set(state);

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/sessions/new", UriKind.Relative));
        request.Headers.Add(AppliedOnce.Queued, "1");
        request.Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token), new("Operation", Guid.NewGuid().ToString()), new("Date", "2027-01-13"), new("Parts[0].Type", "accessory")]);
        var answer = await browser.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.StatusCode);
        Assert.Equal(text, Assert.Single((await answer.ReadHtml()).QuerySelectorAll(".error-msg")).TextContent);
        // « Voir » opens the form to show the entry, although the site takes it no more.
        Assert.Equal("yes", (await (await browser.Get("/sessions/new?kept=1")).ReadHtml()).Body!.GetAttribute("data-kept-entry"));
        Assert.Equal("/", (await browser.Get("/sessions/new")).Headers.Location?.OriginalString);
        // « À envoyer » itself still opens, and gets its token.
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/outbox")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/outbox/session")).StatusCode);
    }

    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    public async Task Every_page_can_be_read_offers_no_change_and_changes_nothing(string state)
    {
        var browser = await Filled();
        var paths = await Paths();
        await Set(state);
        var before = await Digest();
        var closed = Pages().Where(p => p.Metadata.GetMetadata<ChangesAttribute>() is { } c && !(state == ByDate && c.Change == SiteChange.OwnData)).Select(p => paths(Route(p))).ToHashSet();
        string[] allowed = state == ByDate ? ["/signout", "/profile/reset", "/profile/polar/disconnect", "/profile/withings/disconnect"] : ["/signout"];

        var seen = new HashSet<string>();
        var toRead = new Queue<string>(Pages().Where(p => p.Metadata.GetMetadata<ChangesAttribute>() is null && !Route(p).StartsWith("error/", StringComparison.Ordinal) && Route(p) is not ("signout" or "in-the-app" or "offline/pages" or "outbox/session"))
            .Select(p => paths(Route(p))));
        while (toRead.TryDequeue(out var path) && seen.Count < 400)
        {
            if (!seen.Add(path))
            {
                continue;
            }

            var answer = await browser.Get(path);
            if (answer.StatusCode == HttpStatusCode.Redirect && answer.Headers.Location!.OriginalString is var to && to.StartsWith('/') && to != "/")
            {
                // The old address of a page.
                toRead.Enqueue(to);
                continue;
            }

            if (path is "/prs/attempts" or "/get-the-app" or "/start/app" && answer.Headers.Location?.OriginalString == "/")
            {
                // As before: there is no PR to try. The two others only speak on Android (ProposeTheAppTests).
                continue;
            }

            Assert.True(answer.StatusCode == HttpStatusCode.OK, $"{path} answered {(int)answer.StatusCode} {answer.Headers.Location}");
            var page = await answer.ReadHtml();
            foreach (var form in page.QuerySelectorAll("form").Where(f => string.Equals(f.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase)))
            {
                var action = form.GetAttribute("action") ?? path;
                Assert.True(allowed.Contains(action.Split('?')[0]), $"{path} has a form for {action}");
            }

            Assert.True(page.QuerySelector("[hx-post], [hx-put], [hx-delete], [hx-patch], [formaction]") is null, $"{path} sends something with htmx");
            foreach (var href in page.QuerySelectorAll("a[href^='/'], [hx-get]").Select(a => a.GetAttribute("href") ?? a.GetAttribute("hx-get")!))
            {
                var target = href.Split('#')[0];
                Assert.False(closed.Contains(target.Split('?')[0]), $"{path} leads to {href}, which is closed");
                if (target.Length > 0 && !target.StartsWith("/assets/", StringComparison.Ordinal) && !target.StartsWith("/signout", StringComparison.Ordinal))
                {
                    toRead.Enqueue(target);
                }
            }
        }

        Assert.True(seen.Count > 60, $"Only {seen.Count} pages were read.");
        Assert.Equal(before, await Digest());

        // The pages of a change lead home, typed or kept in a bookmark.
        foreach (var path in closed)
        {
            Assert.Equal("/", (await browser.Get(path)).Headers.Location?.OriginalString);
        }
    }

    [Fact]
    public async Task By_date_the_athlete_can_still_disconnect_an_app_and_reset_and_not_connect_one()
    {
        var browser = await Filled();
        await Set(ByDate + ", wearables_user_id = gen_random_uuid(), withings_connected_at = now()");
        var token = await browser.AntiforgeryToken("/profile");

        var connected = await browser.Post("/profile/withings/connect", token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, connected.StatusCode);
        var disconnected = await browser.Post("/profile/withings/disconnect", token, ("Data", "keep"));
        Assert.Equal(HttpStatusCode.Redirect, disconnected.StatusCode);
        Assert.Null(await Db(db => db.Athletes.Select(a => a.WithingsConnectedAt).SingleAsync(Cancel)));

        var reset = await browser.Post("/profile/reset", token, ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal(0, await Db(db => db.Athletes.CountAsync(Cancel)));
    }

    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    public async Task Signing_out_and_in_again_works(string state)
    {
        var browser = await Filled();
        await Set(state);
        var token = await browser.AntiforgeryToken("/profile");

        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post("/signout", token)).StatusCode);

        await _app.SignIn(browser, StubUser.Member("a"));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/sessions")).StatusCode);
    }

    // The gate let the request in, then the switch was committed: the save sees it, whatever the request read before.
    [Theory]
    [InlineData("/prs/new", Switched)]
    [InlineData("/prs/new", ByDate)]
    [InlineData("/profile/reset", Switched)]
    [InlineData("/profile/withings/disconnect", Switched)]
    public async Task A_switch_made_while_a_change_is_on_its_way_refuses_it(string path, string state)
    {
        var browser = await Filled();
        await Set("wearables_user_id = gen_random_uuid(), withings_connected_at = now()");
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Lift();
        await using var connection = new Npgsql.NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        await using var held = await connection.BeginTransactionAsync(Cancel);
        await Execute(connection, $"update athletes set {state}");

        var sent = Task.Run(() => browser.Post(path, token, ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "101"), ("Date", "2027-01-13"), ("Word", "EFFACER"), ("Data", "keep")), Cancel);
        await WaitForALock();
        await held.CommitAsync(Cancel);
        var before = await Digest();
        var answer = await sent;

        Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.StatusCode);
        Assert.True(answer.Headers.Contains(ReadOnlySite.Header));
        Assert.NotNull((await answer.ReadHtml()).QuerySelector("[data-read-only-bar]"));
        Assert.Equal(before, await Digest());
        if (path == "/profile/reset")
        {
            // Nothing is taken from Open Wearables either.
            Assert.DoesNotContain(_wearables.Requests, r => r.Method == HttpMethod.Delete);
        }
    }

    // The same rule for the gate and for the save: midnight is that of the athlete.
    [Fact]
    public async Task The_agreed_day_starts_at_midnight_where_the_athlete_is()
    {
        var browser = await Filled();
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Lift();
        await Set("read_only_from = '2027-01-20', time_zone = 'Pacific/Auckland'");

        // 23:59 on the 19th in Auckland, then midnight; still the 19th in Paris.
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 19, 10, 59, 0, TimeSpan.Zero));
        Assert.Equal(HttpStatusCode.Redirect, (await Record()).StatusCode);
        await Save(allowed: true);
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 19, 11, 0, 0, TimeSpan.Zero));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Record()).StatusCode);
        await Save(allowed: false);

        await Set("time_zone = 'America/Los_Angeles'");
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 20, 7, 59, 0, TimeSpan.Zero));
        Assert.Equal(HttpStatusCode.Redirect, (await Record()).StatusCode);
        await Save(allowed: true);
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 20, 8, 0, 0, TimeSpan.Zero));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Record()).StatusCode);
        await Save(allowed: false);

        Task<HttpResponseMessage> Record() => browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "101"), ("Date", "2027-01-13"));

        async Task Save(bool allowed) => Assert.Equal(allowed, await SaveInARequest(endpoint: null));
    }

    // Whatever writes the logbook in a request, an address of the app that nobody thought of included.
    [Theory]
    [InlineData("time_zone = time_zone", true, true)]
    [InlineData("read_only_from = '2027-01-15'", true, true)]
    [InlineData(ByDate, false, true)]
    [InlineData(Switched, false, false)]
    [InlineData(Deleted, false, false)]
    [InlineData(Never, false, false)]
    public async Task The_save_refuses_by_itself(string state, bool logbook, bool ownData)
    {
        await Filled();
        await Set(state);

        Assert.Equal(logbook, await SaveInARequest(endpoint: null));
        Assert.Equal(logbook, await SaveInARequest(new Endpoint(null, new EndpointMetadataCollection(), "/api/v1/something-new")));
        Assert.Equal(ownData, await SaveInARequest(new Endpoint(null, new EndpointMetadataCollection(new ChangesAttribute(SiteChange.OwnData)), "own data")));
    }

    [Fact]
    public void Every_address_of_the_app_that_is_not_a_reading_was_decided()
    {
        var changes = Endpoints().Where(e => e.RoutePattern.RawText!.StartsWith("/api/", StringComparison.Ordinal))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []).Where(m => m is not ("GET" or "HEAD")).Select(m => $"{m} {e.RoutePattern.RawText}"));

        // One that is missing here: say what it changes, and call it below for an athlete who switched.
        Assert.Equal(ApiChanges.Keys.Order(), changes.Order());
    }

    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    [InlineData(Never)]
    [InlineData(Deleted)]
    public async Task The_phone_goes_on_calling_every_address_of_the_app(string state)
    {
        await Filled();
        await Set(state);
        var phone = AppBackupsTests.Phone(_app, "a");
        var called = new HashSet<string>();

        Assert.Equal(HttpStatusCode.OK, (await phone.Get("/api/v1/me")).StatusCode);

        var content = new ByteArrayContent([1, 2, 3]);
        content.Headers.ContentType = new("application/octet-stream");
        using var sent = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/v1/backups", UriKind.Relative)) { Content = content };
        sent.Headers.Add("Chalker-Backup-Format", "1");
        sent.Headers.Add("Chalker-Backup-Sha256", Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData([1, 2, 3])));
        var backup = await phone.SendAsync(sent, Cancel);
        Assert.Equal(HttpStatusCode.Created, backup.StatusCode);
        called.Add("POST /api/v1/backups");
        Assert.Equal(HttpStatusCode.NoContent, (await phone.DeleteAsync(backup.Headers.Location, Cancel)).StatusCode);
        called.Add("DELETE /api/v1/backups/{id:guid}");

        const string proof = "made-up-proof-0123456789-abcdefghijklmnopqrstuvwxyz";
        var begun = await Relay("polar/sign-in", new { proofHash = Base64Url.EncodeToString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(proof))) });
        called.Add("POST /api/v1/apps/{brand}/sign-in");
        var signIn = begun.GetProperty("state").GetString()!;
        var back = await (await _app.CreateBrowser().Get($"/api/v1/apps/polar/return?code=made-up-code&state={signIn}")).ReadHtml();
        var link = back.QuerySelector("a[href*='connected?']")!.GetAttribute("href")!;
        var code = System.Web.HttpUtility.ParseQueryString(link[link.IndexOf('?', StringComparison.Ordinal)..])["code"];
        Assert.Equal(StubBrands.AccessToken, (await Relay("polar/token", new { state = signIn, code, proof })).GetProperty("accessToken").GetString());
        called.Add("POST /api/v1/apps/{brand}/token");
        Assert.Equal(StubBrands.AccessToken, (await Relay("withings/renewal", new { renewalToken = "made-up-renewal" })).GetProperty("accessToken").GetString());
        called.Add("POST /api/v1/apps/withings/renewal");

        var report = await phone.PostAsJsonAsync(new Uri("/api/v1/reports", UriKind.Relative), new { id = Guid.NewGuid(), title = "A made-up title", description = "A made-up description." }, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, report.StatusCode);
        Assert.Equal(1, _github.Requests);
        called.Add("POST /api/v1/reports");
        var movement = await phone.PostAsJsonAsync(new Uri("/api/v1/movements", UriKind.Relative), new { id = Guid.NewGuid(), name = "Made-up carry", lift = false }, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, movement.StatusCode);
        Assert.Equal(2, _github.Requests);
        called.Add("POST /api/v1/movements");

        // None of these states is changed by them (AppSwitchTests has the switch itself).
        var before = await (await phone.Get("/api/v1/me")).Content.ReadAsStringAsync(Cancel);
        var asked = await phone.PostAsJsonAsync(new Uri("/api/v1/switch", UriKind.Relative), new { copy = "made up", backup = Guid.NewGuid() }, Cancel);
        await AppApiTests.AssertError(asked, HttpStatusCode.Conflict, state == ByDate ? "site_changed" : "already_switched");
        called.Add("POST /api/v1/switch");
        Assert.Equal(before, await (await phone.PostAsJsonAsync(new Uri("/api/v1/athlete", UriKind.Relative), new { }, Cancel)).Content.ReadAsStringAsync(Cancel));
        called.Add("POST /api/v1/athlete");

        Assert.Equal(ApiChanges.Keys.Order(), called.Order());

        async Task<JsonElement> Relay(string path, object body)
        {
            var answer = await phone.PostAsJsonAsync(new Uri("/api/v1/apps/" + path, UriKind.Relative), body, Cancel);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            return JsonElement.Parse(await answer.Content.ReadAsStringAsync(Cancel));
        }
    }

    [Fact]
    public async Task The_home_page_and_the_profile_say_where_the_logbook_is()
    {
        var browser = await Filled();
        await Set(Switched);

        var home = await (await browser.Get("/")).ReadHtml();
        Assert.Equal("Lecture seule. Ton carnet est dans l’appli. Tes données seront supprimées du site à partir du 11 févr. 2027.", Text(home.QuerySelector("[data-read-only-bar]")!));
        Assert.Equal("Ton carnet est dans l’appli Depuis le 12 janv. 2027, tes séances se notent là-bas. Ici, tu peux tout relire.", Text(home.QuerySelector("main .alert")!));
        Assert.Null(home.QuerySelector("#h-todo"));
        var profile = Text((await (await browser.Get("/profile")).ReadHtml()).QuerySelector("main")!);
        Assert.Contains("Dans l’appli depuis", profile, StringComparison.Ordinal);
        Assert.Contains("Dès le 11 févr. 2027", profile, StringComparison.Ordinal);
        Assert.DoesNotContain("Réinitialiser", profile, StringComparison.Ordinal);

        // The day has come, and no backup allowed the deletion yet (13f).
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 2, 12, 9, 0, 0, TimeSpan.Zero));
        home = await (await browser.Get("/")).ReadHtml();
        Assert.Equal("Lecture seule. Ton carnet est dans l’appli. Tes données seront supprimées du site après une sauvegarde de l’appli.", Text(home.QuerySelector("[data-read-only-bar]")!));
        Assert.Contains("Après une sauvegarde de l’appli", Text((await (await browser.Get("/profile")).ReadHtml()).QuerySelector("main")!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task By_date_nothing_speaks_of_a_deletion()
    {
        var browser = await Filled();
        await Set(ByDate);

        var home = await (await browser.Get("/")).ReadHtml();
        Assert.Equal("Lecture seule. Depuis le 5 janv. 2027. Rien n’est supprimé.", Text(home.QuerySelector("[data-read-only-bar]")!));
        Assert.Equal("Tes données sont toujours là Pour noter à nouveau, reprends ton carnet dans l’appli. Un souci avec cette date ? Contacte la personne qui gère Chalker.", Text(home.QuerySelector("main .alert")!));
        var profile = (await (await browser.Get("/profile")).ReadHtml()).QuerySelector("main")!;
        Assert.Contains("Réinitialiser mon compte", Text(profile), StringComparison.Ordinal);
        Assert.Contains("180 cm", Text(profile.QuerySelector("section[aria-labelledby=h-body]")!), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Deleted, "Ton carnet n’est plus ici Il est dans l’appli depuis le 12 janv. 2027. Tes données ont été supprimées du site le 13 janv. 2027. Ton compte sert encore à tes sauvegardes chiffrées.")]
    [InlineData(Never, "Ton carnet est dans l’appli Il n’y a rien sur le site. Ton compte sert à tes sauvegardes chiffrées.")]
    public async Task Without_a_logbook_the_site_is_one_page(string state, string text)
    {
        var browser = await Filled();
        var paths = await Paths();
        await Set(state);

        foreach (var route in Pages().Select(Route).Where(r => !AlwaysOpen.Contains(r)))
        {
            Assert.Equal(ReadOnlySite.GonePath, (await browser.Get(paths(route))).Headers.Location?.OriginalString);
        }

        var page = await (await browser.Get(ReadOnlySite.GonePath)).ReadHtml();
        Assert.StartsWith(text, Text(page.QuerySelector("main")!), StringComparison.Ordinal);
        Assert.Equal("yes", page.Body!.GetAttribute("data-gone"));
        Assert.NotNull(page.QuerySelector("form[action='/signout']"));
        Assert.Null(page.QuerySelector(".mainnav"));
        // The copies on this browser go: the service worker keeps what is listed.
        Assert.Equal(0, JsonElement.Parse(await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(Cancel)).GetProperty("pages").GetArrayLength());
    }

    [Theory]
    [InlineData(Switched)]
    [InlineData(ByDate)]
    public async Task The_pages_copied_to_the_phone_are_copied_again_without_their_buttons(string state)
    {
        var browser = await Filled();
        var before = await Copies(browser);
        await Set(state);

        var after = await Copies(browser);

        Assert.NotEmpty(after);
        // One without a version is fetched again each time.
        Assert.All(after.Where(p => p.Value.Length > 0), p => Assert.NotEqual(before[p.Key], p.Value));
        Assert.Contains(after, p => p.Value.Length > 0);
        Assert.DoesNotContain("/sessions/new", after.Keys);
        Assert.DoesNotContain("/prs/new", after.Keys);
        foreach (var path in after.Keys)
        {
            Assert.True((await browser.Get(path)).StatusCode == HttpStatusCode.OK, path);
        }

        static async Task<Dictionary<string, string>> Copies(HttpClient browser) =>
            JsonElement.Parse(await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(Cancel)).GetProperty("pages").EnumerateArray()
                .ToDictionary(p => p.GetProperty("url").GetString()!, p => p.GetProperty("version").GetString() ?? "");
    }

    // Nobody sees anything of the switch before it is theirs, not even once invited.
    [Theory]
    [InlineData("time_zone = time_zone")]
    [InlineData("app_invited_at = '2027-01-10T09:00:00Z'")]
    [InlineData("read_only_from = '2027-01-15'")]
    public async Task Until_then_every_page_is_the_same_and_every_change_is_taken(string state)
    {
        var browser = await Filled();
        string[] pages = ["/", "/sessions", "/sessions/new", "/prs", "/prs/new", "/lifts", "/skills", "/skills/ring-row", "/muscles", "/profile", "/profile/weight", "/outbox"];
        var before = new List<string>();
        foreach (var page in pages)
        {
            // The list says once that a session was saved.
            await Body(page);
            before.Add(await Body(page));
        }

        await Set(state);

        for (var i = 0; i < pages.Length; i++)
        {
            Assert.Equal(before[i], await Body(pages[i]));
            Assert.DoesNotContain("data-read-only-", before[i], StringComparison.Ordinal);
            Assert.Contains("data-read-only=\"\"", before[i], StringComparison.Ordinal);
        }

        var saved = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", (await Lift()).ToString()), ("Reps", "1"), ("Load", "101"), ("Date", "2027-01-13"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        async Task<string> Body(string path) =>
            Random().Replace(await (await browser.Get(path)).Content.ReadAsStringAsync(Cancel), "");
    }

    [Fact]
    public async Task A_database_that_fails_at_the_gate_shows_the_page_of_the_error()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database;
        await db.ExecuteSqlAsync($"alter table athletes rename to away", TestContext.Current.CancellationToken);

        var page = await browser.Get("/lifts");

        Assert.Equal(HttpStatusCode.InternalServerError, page.StatusCode);
        Assert.Equal("500", (await page.ReadHtml()).QuerySelector("main .big-code")!.TextContent);
    }

    [Fact]
    public async Task One_athlete_who_switched_changes_nothing_for_another()
    {
        await Filled();
        var other = await _app.SignedInBrowser(StubUser.Member("b"));
        await Set(Switched);

        var saved = await other.Post("/prs/new", await other.AntiforgeryToken("/prs/new"), ("Lift", (await Lift()).ToString()), ("Reps", "1"), ("Load", "60"), ("Date", "2027-01-13"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Null((await (await other.Get("/")).ReadHtml()).QuerySelector("[data-read-only-bar]"));
    }

    // Switched: the phone reads Polar and Withings itself. By date only, the athlete has no other place yet.
    [Theory]
    [InlineData(Switched, false)]
    [InlineData(ByDate, true)]
    public async Task The_site_stops_reading_the_apps_of_whoever_switched(string state, bool reads)
    {
        await Filled();
        var user = Guid.NewGuid();
        _wearables.Connections[user] = ("active", null);
        _wearables.PolarConnections[user] = ("active", null);
        await Set($"{state}, wearables_user_id = '{user}', withings_connected_at = now(), polar_connected_at = now()");

        await _app.Services.GetRequiredService<WithingsSync>().ReadAll(Cancel);
        Assert.Equal(reads, _wearables.Requests.Count > 0);
        _wearables.Clear();
        await _app.Services.GetRequiredService<WatchArchive>().ReadAll(Cancel);
        Assert.Equal(reads, _wearables.Requests.Count > 0);
    }

    /// <summary>An athlete with something on every page.</summary>
    private async Task<HttpClient> Filled()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a", "Test Athlete"));
        var token = await browser.AntiforgeryToken("/profile");
        var lift = (await Lift()).ToString();
        await Saves("/prs/new", ("Lift", lift), ("Reps", "1"), ("Load", "100"), ("Date", "2027-01-04"));
        await Saves("/sessions/new", ("Date", "2027-01-12"), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"));
        await Saves("/sessions/plan", ("Date", "2027-01-14T18:00"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        await Saves("/sessions/plan", ("Date", "2027-01-16T18:00"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"));
        await Saves("/skills/ring-row", ("Had", "0"), ("Position", "1"), ("Date", "2027-01-05"));
        await Saves("/profile/height", ("Height", "180"));
        await Saves("/profile/weight/new", ("Weight", "80"), ("Date", "2027-01-05"));
        return browser;

        async Task Saves(string path, params (string, string)[] fields)
        {
            var answer = await browser.Post(path, token, fields);
            Assert.True(answer.StatusCode == HttpStatusCode.Redirect, $"{path} answered {(int)answer.StatusCode}");
        }
    }

    private IEnumerable<RouteEndpoint> Endpoints() => _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    private IEnumerable<RouteEndpoint> Pages() => Endpoints().Where(e => e.Metadata.GetMetadata<PageActionDescriptor>() is not null);

    private static string Route(RouteEndpoint page) => page.RoutePattern.RawText!.TrimStart('/');

    /// <summary>A route of the site with what the athlete has: each address exists.</summary>
    private async Task<Func<string, string>> Paths()
    {
        var record = await Db(db => db.RepMaxRecords.IgnoreQueryFilters().Select(r => r.Id).FirstAsync(Cancel));
        var lift = await Lift();
        var session = await Db(db => db.Sessions.IgnoreQueryFilters().Where(s => !s.IsPlanned).Select(s => s.Id).FirstAsync(Cancel));
        var weight = await Db(db => db.BodyWeights.IgnoreQueryFilters().Select(w => w.Id).FirstAsync(Cancel));
        return route => "/" + Regex.Replace(route, @"\{([^}:?]+)[^}]*\}(?:\$\)\})?", m => m.Groups[1].Value switch
        {
            "id" when route.StartsWith("prs/", StringComparison.Ordinal) => record.ToString(),
            "id" when route.StartsWith("lifts/", StringComparison.Ordinal) => lift.ToString(),
            "id" when route.StartsWith("profile/weight/", StringComparison.Ordinal) => weight.ToString(),
            "id" => session.ToString(),
            "position" => "0",
            "app" => "polar",
            "status" => "404",
            _ when route.StartsWith("sessions/benchmarks/", StringComparison.Ordinal) => "fran",
            _ => route.StartsWith("skills/tree/", StringComparison.Ordinal) ? "all" : "ring-row",
        });
    }

    /// <summary>One value for all that the database holds of the athletes, sign-ins aside.</summary>
    private async Task<string> Digest()
    {
        await using var connection = new Npgsql.NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        var tables = new List<string>();
        await using (var list = new Npgsql.NpgsqlCommand("select table_name from information_schema.tables where table_schema = 'public' and table_name not in ('auth_sessions', 'data_protection_keys') order by 1", connection))
        await using (var reader = await list.ExecuteReaderAsync(Cancel))
        {
            while (await reader.ReadAsync(Cancel))
            {
                tables.Add(reader.GetString(0));
            }
        }

        var all = string.Join(" || ' ' || ", tables.Select(t => $"(select '{t}:' || md5(coalesce(string_agg(t::text, '' order by t::text), '')) from \"{t}\" t)"));
        await using var digest = new Npgsql.NpgsqlCommand("select " + all, connection);
        return (string)(await digest.ExecuteScalarAsync(Cancel))!;
    }

    /// <summary>Changes the logbook from a request at this address; whether the save took it.</summary>
    private async Task<bool> SaveInARequest(Endpoint? endpoint)
    {
        var id = await Db(db => db.Athletes.Where(a => a.Subject == "a").Select(a => a.Id).SingleAsync(Cancel));
        await using var scope = _app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ChalkerClaims.AthleteId, id.ToString())], "test")) };
        context.SetEndpoint(endpoint);
        await using var db = new ChalkerDbContext(
            scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), new CurrentAthlete(new HttpContextAccessor { HttpContext = context }), scope.ServiceProvider.GetRequiredService<SiteRules>());
        var before = await db.RepMaxRecords.CountAsync(Cancel);
        db.RepMaxRecords.Remove(await db.RepMaxRecords.OrderBy(r => r.CreatedAt).FirstAsync(Cancel));
        await using var transaction = await db.Database.BeginTransactionAsync(Cancel);
        try
        {
            await db.SaveChangesAsync(Cancel);
            Assert.Equal(before - 1, await db.RepMaxRecords.CountAsync(Cancel));
            return true;
        }
        catch (SiteIsReadOnlyException)
        {
            Assert.Equal(before, await db.RepMaxRecords.CountAsync(Cancel));
            return false;
        }
    }

    private async Task WaitForALock()
    {
        for (var i = 0; i < 200; i++)
        {
            if (await Db(db => db.Database.SqlQueryRaw<int>("select count(*)::int as \"Value\" from pg_stat_activity where datname = current_database() and wait_event_type = 'Lock'").SingleAsync(Cancel)) > 0)
            {
                return;
            }

            await Task.Delay(50, Cancel);
        }

        Assert.Fail("The change never waited for the switch.");
    }

    private static (string, string) Refusal(IHtmlDocument page)
    {
        var refusal = page.QuerySelector("[data-read-only-refusal]")!;
        return (refusal.QuerySelector(".alert-title")!.TextContent, refusal.QuerySelector("p:not(.alert-title)")!.TextContent);
    }

    private static string Text(AngleSharp.Dom.IElement element) => Regex.Replace(element.TextContent, @"\s+", " ").Trim();

    private Task<Guid> Lift() => Db(db => db.Movements.Where(m => m.NameKey == "back squat").Select(m => m.Id).SingleAsync(Cancel));

    private Task<int> Set(string columns) => Db(db => db.Database.ExecuteSqlRawAsync(string.Create(CultureInfo.InvariantCulture, $"update athletes set {columns} where subject = 'a'"), Cancel));

    private Task<string> ConnectionString() => Task.FromResult(_app.Services.GetRequiredService<ChalkerSettings>().Database.ConnectionString);

    private static async Task Execute(Npgsql.NpgsqlConnection connection, string sql)
    {
        await using var command = new Npgsql.NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private async Task<T> Db<T>(Func<ChalkerDbContext, Task<T>> work)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    /// <summary>What differs between two readings of a page: the antiforgery token, and the identifier that the form gives to a movement it may add.</summary>
    [GeneratedRegex("""name="__RequestVerificationToken"[^>]*|(?<=value=")[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f-]{21}""")]
    private static partial Regex Random();

    private sealed class GitHubStub : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));
        }
    }
}
