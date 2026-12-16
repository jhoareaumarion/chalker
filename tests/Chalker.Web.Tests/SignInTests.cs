using System.Net;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #17: sign in to Chalker with my Keycloak account.
public class SignInTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_page_without_a_session_redirects_to_Keycloak_with_code_flow_and_PKCE()
    {
        var response = await _app.CreateBrowser().Get("/?from=test");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var query = QueryHelpers.ParseQuery(response.Headers.Location!.Query);
        Assert.Equal("code", query["response_type"]);
        // No response_mode means "query", the default for the code flow: never a cross-site form POST.
        Assert.True(!query.ContainsKey("response_mode") || query["response_mode"] == "query");
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(query["code_challenge"]));
        Assert.False(string.IsNullOrEmpty(query["state"]));
        Assert.False(string.IsNullOrEmpty(query["nonce"]));
        Assert.Equal("openid profile email", query["scope"]);
        Assert.Equal("https://chalker.test/signin-oidc", query["redirect_uri"]);
    }

    [Fact]
    public async Task After_logging_in_I_land_on_the_page_I_requested()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var browser = _app.CreateBrowser();

        var callback = await _app.SignIn(browser, StubUser.Member(), "/?from=test");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/?from=test", callback.Headers.Location!.OriginalString);
        var home = await browser.Get("/?from=test");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    // #448, #511, ADR 0044: the sign-in that creates the athlete opens the welcome page of the first arrival.
    [Fact]
    public async Task The_sign_in_that_creates_the_athlete_opens_the_welcome_page_instead_of_the_page_requested()
    {
        var browser = _app.CreateBrowser();

        var callback = await _app.SignIn(browser, StubUser.Member(), "/sessions");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/start", callback.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/start")).StatusCode);
    }

    [Fact]
    public async Task A_later_sign_in_opens_the_home_page_and_a_non_member_is_not_sent_to_the_first_arrival()
    {
        await _app.SignedInBrowser(StubUser.Member());

        var again = await _app.SignIn(_app.CreateBrowser(), StubUser.Member());
        var outsider = await _app.SignIn(_app.CreateBrowser(), StubUser.Member("outsider") with { Groups = [] });

        Assert.Equal("/", again.Headers.Location!.OriginalString);
        Assert.NotEqual("/start", outsider.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_session_cookie_is_secure_httponly_and_lax_and_holds_no_token()
    {
        var browser = _app.CreateBrowser();

        var callback = await _app.SignIn(browser, StubUser.Member());

        var cookie = Assert.Single(callback.Headers.GetValues("Set-Cookie"), c => c.StartsWith(Authentication.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        // Persistent, so that closing the browser does not sign the athlete out.
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);

        // The ticket is on the server, and of the tokens only the ID token is kept (for sign-out).
        await using var scope = _app.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().AuthSessions.SingleAsync(TestContext.Current.CancellationToken);
        var ticket = scope.ServiceProvider.GetRequiredService<DbTicketStore>().Unprotect(row.Ticket)!;
        Assert.Equal(["id_token"], ticket.Properties.GetTokens().Select(t => t.Name));
        Assert.InRange(row.ExpiresAt - row.CreatedAt, TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1), TimeSpan.FromHours(24));
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("")]
    public async Task A_callback_with_a_wrong_or_missing_state_is_rejected_without_a_session(string state)
    {
        var browser = _app.CreateBrowser();
        var challenge = await browser.Get("/");
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        var code = _app.Idp.IssueCode(StubUser.Member(), query["nonce"]!, query["code_challenge"]!);

        var callback = await browser.Get($"/signin-oidc?code={code}" + (state.Length > 0 ? $"&state={state}" : ""));

        Assert.Equal("/error/400", callback.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Get("/error/400")).StatusCode);
        await AssertNoSession(browser);
    }

    public static TheoryData<TokenFaults> InvalidTokens() =>
    [
        new TokenFaults(Issuer: "https://evil.test/realms/test"),
        new TokenFaults(Audience: "another-client"),
        new TokenFaults(Expired: true),
        new TokenFaults(SignedByAnotherKey: true),
    ];

    [Theory]
    [MemberData(nameof(InvalidTokens))]
    public async Task An_ID_token_with_a_wrong_issuer_audience_expiry_or_signature_is_rejected(TokenFaults faults)
    {
        var browser = _app.CreateBrowser();

        var callback = await _app.SignIn(browser, StubUser.Member(), faults: faults);

        Assert.Equal("/error/400", callback.Headers.Location!.OriginalString);
        await AssertNoSession(browser);
    }

    [Fact]
    public async Task The_page_shows_my_display_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(name: "Enzo Muzart"));

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal("Enzo Muzart", page.QuerySelector(".topbar-who span")!.TextContent);
        Assert.Contains("Enzo Muzart", page.QuerySelector("h1")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_name_claim_the_display_name_is_the_username()
    {
        var browser = await _app.SignedInBrowser(new StubUser("athlete-b", Name: null, PreferredUsername: "lea", "chalker"));

        var page = await (await browser.Get("/")).ReadHtml();

        Assert.Equal("lea", page.QuerySelector(".topbar-who span")!.TextContent);
    }

    [Fact]
    public async Task After_24_hours_the_next_request_goes_through_Keycloak_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        _app.Time.Advance(TimeSpan.FromHours(23));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/")).StatusCode);

        _app.Time.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        var response = await browser.Get("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task When_Keycloak_is_unreachable_I_see_a_French_error_page_not_a_stack_trace()
    {
        _app.Idp.Down = true;
        var browser = _app.CreateBrowser();

        var response = await browser.Get("/");
        Assert.Equal(Authentication.SigninUnavailablePath, response.Headers.Location!.OriginalString);
        var page = await browser.Get(Authentication.SigninUnavailablePath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, page.StatusCode);
        var html = await page.ReadHtml();
        Assert.Equal("fr", html.DocumentElement.GetAttribute("lang"));
        Assert.Equal("Connexion indisponible", html.QuerySelector("h1")!.TextContent);
        Assert.DoesNotContain("Exception", html.Source.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task When_Keycloak_fails_during_the_callback_I_see_the_same_page()
    {
        var browser = _app.CreateBrowser();
        var challenge = await browser.Get("/");
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        var code = _app.Idp.IssueCode(StubUser.Member(), query["nonce"]!, query["code_challenge"]!);
        _app.Idp.Down = true;

        var callback = await browser.Get($"/signin-oidc?code={code}&state={Uri.EscapeDataString(query["state"]!)}");

        Assert.Equal(Authentication.SigninUnavailablePath, callback.Headers.Location!.OriginalString);
    }

    private async Task AssertNoSession(HttpClient browser)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().AuthSessions.AnyAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Get("/")).StatusCode);
    }
}
