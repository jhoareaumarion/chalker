using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #192: what is kept on the phone is one athlete's, and goes when they sign out.
public sealed class OfflinePrivacyTests(PostgresServer postgres)
{
    private const string Owner = "async () => (await (await caches.open('chalker-pages')).match('/_athlete'))?.text() ?? null";

    [Fact]
    public async Task Another_athlete_signing_in_erases_what_was_kept()
    {
        await using var phone = await Phone.Open(postgres, StubUser.Member("athlete-a"));
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/profile");
        var first = await page.EvaluateAsync<string>(Owner);
        await page.EvaluateAsync("async () => (await caches.open('chalker-pages')).put('/sessions', new Response('of the first'))");

        // The first athlete's sign-in ends without a sign-out, and another one signs in. The worker is set aside
        // meanwhile: the test cannot play Keycloak through it.
        await page.EvaluateAsync("async () => (await navigator.serviceWorker.getRegistration()).unregister()");
        await phone.Context.ClearCookiesAsync();
        await phone.SignIn(StubUser.Member("athlete-b"));
        await phone.WaitForTheWorker();
        await page.Visit("/profile");

        Assert.NotEqual(first, await page.EvaluateAsync<string>(Owner));
        // By then the worker may have copied the other athlete's own page there.
        Assert.NotEqual("of the first", await page.EvaluateAsync<string>("async () => (await (await caches.open('chalker-pages')).match('/sessions'))?.text() ?? null"));
    }

    [Fact]
    public async Task Signing_out_needs_the_network_and_erases_the_kept_pages()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/profile");
        var button = page.Locator("main form[data-signout] button");
        // A load that fails while the containers of other tests start shows the offline page, which then replaces itself.
        await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 30_000 });

        await phone.CutNetwork();
        await button.ClickAsync();
        await Assertions.Expect(page.Locator("main [data-signout-offline]")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => caches.has('chalker-pages')"));
        await phone.RestoreNetwork();

        // The end of the Keycloak session is not played: the browser is sent to a public page instead.
        await phone.Context.RouteAsync($"{phone.App.Url}signout", async route =>
        {
            var answer = await route.FetchAsync(new() { MaxRedirects = 0 });
            var headers = new Dictionary<string, string>(answer.Headers) { ["location"] = "/offline" };
            await route.FulfillAsync(new() { Response = answer, Headers = headers });
        });
        await button.ClickAsync();
        await page.WaitForURLAsync("**/offline");

        Assert.False(await page.EvaluateAsync<bool>("() => caches.has('chalker-pages')"));
    }
}
