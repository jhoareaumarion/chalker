using System.Net;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #20: sign out of Chalker.
public class SignOutTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Signing_out_destroys_the_session_clears_the_cookie_and_ends_the_Keycloak_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");

        var response = await browser.Post("/signout", token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), location.ToString(), StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.False(string.IsNullOrEmpty(query["id_token_hint"]));
        Assert.Equal("https://chalker.test/signout-callback-oidc", query["post_logout_redirect_uri"]);

        var cleared = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(Authentication.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("expires=Thu, 01 Jan 1970", cleared, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await SessionCount());
        // #192: the browser erases what it keeps for Chalker.
        Assert.Equal("\"storage\"", Assert.Single(response.Headers.GetValues("Clear-Site-Data")));
    }

    [Fact]
    public async Task Only_an_athletes_own_responses_name_the_athlete()
    {
        var first = await _app.SignedInBrowser(StubUser.Member("athlete-a"));
        var second = await _app.SignedInBrowser(StubUser.Member("athlete-b"));

        var a = Assert.Single((await first.Get("/profile")).Headers.GetValues("Chalker-Athlete"));
        var b = Assert.Single((await second.Get("/profile")).Headers.GetValues("Chalker-Athlete"));

        Assert.NotEqual(a, b);
        Assert.False((await _app.CreateBrowser().Get("/offline")).Headers.Contains("Chalker-Athlete"));
    }

    [Fact]
    public async Task After_signing_out_a_copied_cookie_and_a_reload_lead_to_the_login()
    {
        var browser = _app.CreateBrowser();
        var callback = await _app.SignIn(browser, StubUser.Member());
        var copiedCookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(Authentication.CookieName + "=", StringComparison.Ordinal)).Split(';')[0];
        var token = await browser.AntiforgeryToken("/profile");
        await browser.Post("/signout", token);

        var reload = await browser.Get("/profile");
        Assert.Equal(HttpStatusCode.Redirect, reload.StatusCode);
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), reload.Headers.Location!.ToString(), StringComparison.Ordinal);

        // A copy of the old cookie does not work either: the session is gone from the server.
        var other = _app.CreateBrowser();
        other.DefaultRequestHeaders.Add("Cookie", copiedCookie);
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), (await other.Get("/profile")).Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pages_are_never_cached_so_the_back_button_shows_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/profile");

        Assert.Contains("no-store", response.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_out_without_an_antiforgery_token_is_refused_with_403()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/signout", antiforgeryToken: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(1, await SessionCount());
    }

    [Fact]
    public async Task Sign_out_is_a_form_post_not_a_link()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();

        Assert.Empty(page.QuerySelectorAll("a[href='/signout']"));
        Assert.NotEmpty(page.QuerySelectorAll("form[method=post][action='/signout'] input[name=__RequestVerificationToken]"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Get("/signout")).StatusCode);
        Assert.Equal(1, await SessionCount());
    }

    [Fact]
    public async Task A_user_outside_the_group_can_sign_out_from_the_403_page()
    {
        var browser = await _app.SignedInBrowser(new StubUser("stranger", "Stranger", "stranger"));
        var token = await browser.AntiforgeryToken(Authentication.AccessDeniedPath);

        var response = await browser.Post("/signout", token);

        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), response.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, await SessionCount());
    }

    private async Task<int> SessionCount()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().AuthSessions.CountAsync(TestContext.Current.CancellationToken);
    }
}
