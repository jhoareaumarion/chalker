using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1149: the server recognises an athlete by the access token of the app.
public class AppApiTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Audience = "chalker-api";
    private const string Me = "/api/v1/me";

    private readonly DirectoryInfo _backups = Directory.CreateTempSubdirectory("chalker-api-");
    private readonly ObservedFactory _app = new(postgres) { Settings = { ["Chalker:Api:Audience"] = Audience } };

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Backups:Path"] = _backups.FullName;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _backups.Delete(recursive: true);
    }

    [Fact]
    public async Task A_member_who_is_an_athlete_is_told_who_they_are_and_the_oldest_app_accepted()
    {
        await _app.SignedInBrowser(StubUser.Member("a", "Enzo Muzart"));
        await _app.SignedInBrowser(StubUser.Member("b", "Someone Else"));

        // A parameter naming another athlete changes nothing.
        var response = await Phone(Token(StubUser.Member("a"))).Get(Me + "?athlete=b&sub=b");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        var body = await Json(response);
        Assert.Equal((await AthleteOf("a")).Id, body.GetProperty("athlete").GetProperty("id").GetGuid());
        Assert.Equal("Enzo Muzart", body.GetProperty("athlete").GetProperty("displayName").GetString());
        Assert.True(Version.TryParse(body.GetProperty("oldestAppVersion").GetString(), out _));
    }

    public static TheoryData<string, TokenFaults> BadTokens() => new()
    {
        { "expired", new TokenFaults(Expired: true) },
        { "signature", new TokenFaults(SignedByAnotherKey: true) },
        { "unsigned", new TokenFaults(NotSigned: true) },
        { "HS256 with the public key", new TokenFaults(SignedWithThePublicKey: true) },
        { "issuer", new TokenFaults(Issuer: "https://idp.test/realms/other") },
        { "audience of the site, as its ID token", new TokenFaults(Audience: StubIdentityProvider.ClientId) },
        { "audience of another service", new TokenFaults(Audience: "account") },
    };

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task A_token_that_is_not_valid_gets_401(string fault, TokenFaults faults)
    {
        await _app.SignedInBrowser(StubUser.Member("a"));

        var response = await Phone(_app.Idp.AccessToken(StubUser.Member("a"), Audience, faults)).Get(Me);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, fault);
        await AssertError(response, HttpStatusCode.Unauthorized, "invalid_token");
    }

    // #1088: whatever the app asks for, and however, the token comes first.
    [Theory]
    [InlineData("GET", "/api/v1/me")]
    [InlineData("GET", "/api/v1/export")]
    [InlineData("GET", "/api/v1/export/wearable-records")]
    [InlineData("GET", "/api/v1/backups")]
    [InlineData("POST", "/api/v1/backups")]
    [InlineData("GET", "/api/v1/backups/0198c0de-0000-7000-8000-000000000001")]
    [InlineData("DELETE", "/api/v1/backups/0198c0de-0000-7000-8000-000000000001")]
    [InlineData("POST", "/api/v1/apps/polar/sign-in")]
    [InlineData("POST", "/api/v1/apps/polar/token")]
    [InlineData("POST", "/api/v1/apps/withings/renewal")]
    [InlineData("GET", "/api/v1/an-address-to-come")]
    public async Task Every_address_refuses_a_missing_expired_or_foreign_token_and_an_account_outside_the_organization(string method, string path)
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var member = StubUser.Member("a");
        var refused = new (string? Token, HttpStatusCode Status, string Error)[]
        {
            (null, HttpStatusCode.Unauthorized, "invalid_token"),
            (_app.Idp.AccessToken(member, Audience, new TokenFaults(Expired: true)), HttpStatusCode.Unauthorized, "invalid_token"),
            (_app.Idp.AccessToken(member, Audience, new TokenFaults(SignedByAnotherKey: true)), HttpStatusCode.Unauthorized, "invalid_token"),
            (_app.Idp.AccessToken(member, Audience, new TokenFaults(Issuer: "https://idp.test/realms/other")), HttpStatusCode.Unauthorized, "invalid_token"),
            (_app.Idp.AccessToken(member, Audience, new TokenFaults(Audience: "account")), HttpStatusCode.Unauthorized, "invalid_token"),
            (Token(new StubUser("a")), HttpStatusCode.Forbidden, "not_a_member"),
            (Token(StubUser.Member("new")), HttpStatusCode.Forbidden, "unknown_athlete"),
        };

        foreach (var (token, status, error) in refused)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (token is not null)
            {
                request.Headers.Authorization = new("Bearer", token);
            }

            await AssertError(await _app.CreateBrowser().SendAsync(request, TestContext.Current.CancellationToken), status, error);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer")]
    [InlineData("Bearer not-a-token")]
    [InlineData("Basic YTpi")]
    public async Task No_token_gets_401_and_no_redirect(string? authorization)
    {
        var phone = _app.CreateBrowser();
        if (authorization is not null)
        {
            phone.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        }

        await AssertError(await phone.Get(Me), HttpStatusCode.Unauthorized, "invalid_token");
        // Nor in the address, where it would be logged on the way.
        await AssertError(await phone.Get(Me + "?access_token=" + Token(StubUser.Member())), HttpStatusCode.Unauthorized, "invalid_token");
    }

    [Fact]
    public async Task The_cookie_alone_gets_401_and_does_not_help_a_token()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/profile")).StatusCode);

        await AssertError(await browser.Get(Me), HttpStatusCode.Unauthorized, "invalid_token");

        // The cookie of a member next to the token of someone who is not one.
        browser.DefaultRequestHeaders.Authorization = new("Bearer", Token(new StubUser("stranger")));
        await AssertError(await browser.Get(Me), HttpStatusCode.Forbidden, "not_a_member");
    }

    [Theory]
    [InlineData("")]
    [InlineData("other")]
    [InlineData("Chalker")]
    public async Task An_account_outside_the_organization_gets_403_even_if_it_was_an_athlete(string group)
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var removed = new StubUser("a", Groups: group.Length == 0 ? [] : [group]);

        await AssertError(await Phone(Token(removed)).Get(Me), HttpStatusCode.Forbidden, "not_a_member");
    }

    [Fact]
    public async Task A_member_who_never_signed_in_on_the_site_gets_403_and_no_athlete_is_created()
    {
        // A claim of the token cannot pass for the athlete Chalker finds.
        await _app.SignedInBrowser(StubUser.Member("a"));
        var forged = _app.Idp.AccessToken(StubUser.Member("new"), Audience, null, ("chalker_athlete", (await AthleteOf("a")).Id.ToString()));

        await AssertError(await Phone(forged).Get(Me), HttpStatusCode.Forbidden, "unknown_athlete");

        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Equal(1, await db.Athletes.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_ownership_filter_follows_the_token()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        await _app.SignedInBrowser(StubUser.Member("b"));
        var a = await AthleteOf("a");
        await AddRecord(a.Id);

        Assert.Equal(HttpStatusCode.OK, (await Phone(Token(StubUser.Member("a"))).Get(Me)).StatusCode);
        Assert.Equal((a.Id, 1), _app.LastSeen);

        Assert.Equal(HttpStatusCode.OK, (await Phone(Token(StubUser.Member("b"))).Get(Me)).StatusCode);
        Assert.Equal(((await AthleteOf("b")).Id, 0), _app.LastSeen);
    }

    [Fact]
    public async Task An_unknown_address_or_method_gets_404_in_JSON()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(Token(StubUser.Member("a")));

        await AssertError(await phone.Get("/api/v1/nothing"), HttpStatusCode.NotFound, "not_found");
        await AssertError(await phone.Get("/api"), HttpStatusCode.NotFound, "not_found");
        await AssertError(await phone.PostAsync(new Uri(Me, UriKind.Relative), null, TestContext.Current.CancellationToken), HttpStatusCode.NotFound, "not_found");
    }

    // The site answers an address that is not under /api for its own pipeline: never with what the app would get.
    [Theory]
    [InlineData("//api/v1/me")]
    [InlineData("/api//v1/me")]
    [InlineData("/api/v1//me")]
    [InlineData("/api/v1/me/")]
    [InlineData("///api///v1///me")]
    [InlineData("/api%2Fv1%2Fme")]
    [InlineData("/%2Fapi/v1/me")]
    [InlineData("/%61pi/v1/me")]
    [InlineData("/api/%761/me")]
    [InlineData("/profile/%2e%2e/api/v1/me")]
    [InlineData("/api%5Cv1%5Cme")]
    public async Task Encoded_or_doubled_slashes_reach_no_address_of_the_app_without_a_token(string path)
    {
        var signedIn = await _app.SignedInBrowser(StubUser.Member("a", "Enzo Muzart"));
        var address = new Uri(ChalkerFactory.PublicUrl.GetLeftPart(UriPartial.Authority) + path);

        foreach (var client in new[] { _app.CreateBrowser(), signedIn })
        {
            var response = await client.GetAsync(address, TestContext.Current.CancellationToken);

            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Redirect, HttpStatusCode.NotFound });
            Assert.DoesNotContain("oldestAppVersion", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
    }

    // #554: the token outlives the account, and must not bring it back.
    [Fact]
    public async Task A_token_used_after_the_account_was_reset_gets_403()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(Token(StubUser.Member("a")));
        Assert.Equal(HttpStatusCode.OK, (await phone.Get(Me)).StatusCode);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));
        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), reset.Headers.Location!.ToString(), StringComparison.Ordinal);

        await AssertError(await phone.Get(Me), HttpStatusCode.Forbidden, "unknown_athlete");
        await using var scope = _app.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Keycloak_out_of_reach_gets_503_and_no_page()
    {
        _app.Idp.Down = true;

        await AssertError(await Phone(Token(StubUser.Member())).Get(Me), HttpStatusCode.ServiceUnavailable, "unavailable");
    }

    [Fact]
    public async Task The_log_has_the_route_and_the_athlete_and_never_the_token()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var good = Token(StubUser.Member("a"));
        var bad = _app.Idp.AccessToken(StubUser.Member("a"), Audience, new TokenFaults(Expired: true));

        await Phone(good).Get(Me);
        await Phone(bad).Get(Me);
        await Phone("not.a.token").Get(Me);

        var logs = _app.Logs.Lines.ToList();
        var id = (await AthleteOf("a")).Id.ToString();
        Assert.Contains(logs, l => l.Contains("GET /api/v1/me answered 200", StringComparison.Ordinal) && l.Contains(id, StringComparison.Ordinal));
        Assert.Contains(logs, l => l.Contains("App token refused: SecurityTokenExpiredException", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("eyJ", StringComparison.Ordinal) || l.Contains("not.a.token", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(good.Split('.')[2], StringComparison.Ordinal) || l.Contains(bad.Split('.')[2], StringComparison.Ordinal));
    }

    private string Token(StubUser user) => _app.Idp.AccessToken(user, Audience);

    private HttpClient Phone(string token)
    {
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return phone;
    }

    private async Task<Athlete> AthleteOf(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Athletes.SingleAsync(a => a.Subject == subject, TestContext.Current.CancellationToken);
    }

    private async Task AddRecord(Guid athlete)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var lift = await db.Movements.FirstAsync(m => m.IsLift, TestContext.Current.CancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.RepMaxRecords.Add(RepMaxRecord.Create(lift.Id, RepMaxInput.Validate(1, "100", today, null, today).Value!, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    internal static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(status == HttpStatusCode.Unauthorized ? ["Bearer"] : [], response.Headers.WwwAuthenticate.Select(h => h.ToString()));
        Assert.Equal(error, (await Json(response)).GetProperty("error").GetString());
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>After each request, notes the athlete it ran for and how many records the ownership filter lets it read.</summary>
    private sealed class ObservedFactory(PostgresServer postgres) : ChalkerFactory(postgres)
    {
        public (Guid? Athlete, int Records) LastSeen { get; private set; }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new Observer(this)));
        }

        private sealed class Observer(ObservedFactory factory) : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                app.Use(async (context, nextMiddleware) =>
                {
                    await nextMiddleware(context);
                    var db = context.RequestServices.GetRequiredService<ChalkerDbContext>();
                    factory.LastSeen = (context.RequestServices.GetRequiredService<CurrentAthlete>().Id, await db.RepMaxRecords.CountAsync());
                });
                next(app);
            };
        }
    }
}

// Off by default: without its setting the server has no address for the app.
public class AppApiOffTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/")]
    [InlineData("/API/v1/me")]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/nothing")]
    public async Task Every_address_answers_404(string path)
    {
        var signedIn = await _app.SignedInBrowser(StubUser.Member());
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(), "chalker-api"));

        foreach (var client in new[] { _app.CreateBrowser(), signedIn, phone })
        {
            await AppApiTests.AssertError(await client.Get(path), HttpStatusCode.NotFound, "not_found");
            await AppApiTests.AssertError(await client.PostAsync(new Uri(path, UriKind.Relative), null, TestContext.Current.CancellationToken), HttpStatusCode.NotFound, "not_found");
        }
    }
}
