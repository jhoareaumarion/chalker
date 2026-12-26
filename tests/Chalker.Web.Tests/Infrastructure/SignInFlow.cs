using System.Net;
using Microsoft.AspNetCore.WebUtilities;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>Plays the browser and the Keycloak login page through a complete sign-in.</summary>
public static class SignInFlow
{
    /// <summary>
    /// Requests <paramref name="path"/> without a session, follows the redirect to the stub's
    /// authorisation endpoint, "logs in" as <paramref name="user"/> and returns the callback's answer.
    /// </summary>
    public static async Task<HttpResponseMessage> SignIn(
        this ChalkerFactory app, HttpClient browser, StubUser user, string path = "/", TokenFaults? faults = null)
    {
        var challenge = await browser.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        return await app.Callback(browser, user, challenge, faults);
    }

    /// <summary>The same, from the answer that sends the browser to Keycloak.</summary>
    public static async Task<HttpResponseMessage> Callback(
        this ChalkerFactory app, HttpClient browser, StubUser user, HttpResponseMessage challenge, TokenFaults? faults = null)
    {
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var authorize = challenge.Headers.Location!;
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), authorize.ToString(), StringComparison.Ordinal);

        var query = QueryHelpers.ParseQuery(authorize.Query);
        var code = app.Idp.IssueCode(user, query["nonce"]!, query["code_challenge"]!, faults);
        var callback = new Uri(query["redirect_uri"]!);
        return await browser.GetAsync(
            new Uri($"{callback.AbsolutePath}?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(query["state"]!)}", UriKind.Relative),
            TestContext.Current.CancellationToken);
    }

    /// <summary>A browser signed in as <paramref name="user"/>, back on the home page.</summary>
    public static async Task<HttpClient> SignedInBrowser(this ChalkerFactory app, StubUser user)
    {
        var browser = app.CreateBrowser();
        var callback = await app.SignIn(browser, user);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        return browser;
    }
}
