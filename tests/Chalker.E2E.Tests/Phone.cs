using System.Collections.Concurrent;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

/// <summary>
/// Chromium at the width of a small phone, signed in through the stub identity provider. A console
/// error, a page error or a Content-Security-Policy violation fails the test, except while the network is cut.
/// </summary>
public sealed class Phone : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> _errors = new();
    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private bool _cut;

    private Phone(IPlaywright playwright, IBrowser browser, IBrowserContext context, IPage page, BrowserApp app)
    {
        (_playwright, _browser, Context, Page, App) = (playwright, browser, context, page, app);
    }

    public IBrowserContext Context { get; }

    public IPage Page { get; }

    public BrowserApp App { get; }

    /// <summary>Set while a test provokes failed requests, which the browser reports in the console.</summary>
    public bool ExpectErrors { get; set; }

    public static async Task<Phone> Open(PostgresServer postgres, StubUser? user = null, Action<BrowserApp>? configure = null)
    {
        // Does nothing when this version of Chromium is already there.
        var exit = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        Assert.Equal(0, exit);

        var app = new BrowserApp(postgres);
        configure?.Invoke(app);
        await app.InitializeAsync();
        app.StartServer();

        var playwright = await Playwright.CreateAsync();
        // The flag, not the context's IgnoreHTTPSErrors: only the flag lets a service worker register.
        var browser = await playwright.Chromium.LaunchAsync(new() { Args = ["--ignore-certificate-errors"] });
        var context = await browser.NewContextAsync(new()
        {
            BaseURL = app.Url.ToString(),
            ViewportSize = new() { Width = 360, Height = 740 },
            Locale = "fr-FR",
            IgnoreHTTPSErrors = true,
        });
        var page = await context.NewPageAsync();
        var phone = new Phone(playwright, browser, context, page, app);
        page.Console += (_, message) => phone.Report(message.Type == "error", $"{message.Text} ({message.Location})");
        page.PageError += (_, error) => phone.Report(true, error);
        await phone.SignIn(user ?? StubUser.Member());
        return phone;
    }

    /// <summary>A page whose requests the test can hold (<c>page.RouteAsync</c>): a service worker would answer them out of its reach.</summary>
    public async Task<IPage> PageWithoutServiceWorker()
    {
        var context = await _browser.NewContextAsync(new()
        {
            BaseURL = App.Url.ToString(),
            ViewportSize = new() { Width = 360, Height = 740 },
            Locale = "fr-FR",
            IgnoreHTTPSErrors = true,
            ServiceWorkers = ServiceWorkerPolicy.Block,
            StorageState = await Context.StorageStateAsync(),
        });
        return await context.NewPageAsync();
    }

    /// <summary>A page of the same phone, signed in as it is, with the script turned off.</summary>
    public async Task<IPage> PageWithoutScript()
    {
        var context = await _browser.NewContextAsync(new()
        {
            BaseURL = App.Url.ToString(),
            ViewportSize = new() { Width = 360, Height = 740 },
            Locale = "fr-FR",
            IgnoreHTTPSErrors = true,
            JavaScriptEnabled = false,
            StorageState = await Context.StorageStateAsync(),
        });
        return await context.NewPageAsync();
    }

    /// <summary>The server stops answering and the browser reports no network.</summary>
    public async Task CutNetwork()
    {
        _cut = true;
        App.Unreachable = true;
        await Context.SetOfflineAsync(true);
    }

    public async Task RestoreNetwork()
    {
        // Playwright gives the network back to the page, then to the service worker. A page answered in between would
        // reload through a worker still offline, and get its copy again: the answers wait for both.
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        App.Answering = both.Task;
        App.Unreachable = false;
        await Context.SetOfflineAsync(false);
        both.SetResult();
        _cut = false;
    }

    /// <summary>Waits until the service worker has kept its files and controls the page.</summary>
    public Task WaitForTheWorker() => WaitForTheWorker(Page);

    /// <summary>
    /// The same, for a given page. A page that is loading at the moment the worker becomes active is missed by its
    /// <c>clients.claim()</c> and stays without it until the next load: that page is loaded again.
    /// </summary>
    internal static async Task WaitForTheWorker(IPage page)
    {
        if (!await Controlled(page))
        {
            await page.ReloadAsync();
            Assert.True(await Controlled(page), $"The service worker does not control {page.Url}.");
        }
    }

    /// <summary>Whether the worker, once active, controls the page, with 2 s for its claim to arrive.</summary>
    private static Task<bool> Controlled(IPage page) =>
        // Not WaitForFunctionAsync: it evaluates a string, which the Content-Security-Policy refuses.
        page.EvaluateAsync<bool>(
            """
            async () => {
              const { active } = await navigator.serviceWorker.ready;
              while (active.state === 'activating') await new Promise((done) => setTimeout(done, 50));
              for (let i = 0; i < 40 && !navigator.serviceWorker.controller; i++) await new Promise((done) => setTimeout(done, 50));
              return Boolean(navigator.serviceWorker.controller);
            }
            """).WaitAsync(TimeSpan.FromMinutes(1));

    /// <summary>Waits until the pages have been copied to the phone.</summary>
    public Task WaitForTheCopies() =>
        Page.EvaluateAsync(
            """
            async () => {
              while (!(await caches.match('/_kept', { cacheName: 'chalker-pages' }))) {
                // A run stopped by a failed load is not started again by itself.
                (await navigator.serviceWorker.ready).active.postMessage('keep');
                await new Promise((done) => setTimeout(done, 200));
              }
            }
            """).WaitAsync(TimeSpan.FromMinutes(3));

    public async Task AssertNoHorizontalScroll()
    {
        // Without its style sheet yet, the page a form has just opened is wider than the phone.
        await Page.WaitForLoadStateAsync();
        Assert.True(
            await Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
            $"{Page.Url} scrolls horizontally.");
    }

    public async ValueTask DisposeAsync()
    {
        await Context.CloseAsync();
        await _browser.CloseAsync();
        _playwright.Dispose();
        await App.DisposeAsync();
        Assert.True(_errors.IsEmpty, string.Join(Environment.NewLine, _errors) + Environment.NewLine + string.Join(Environment.NewLine, App.Logs.Lines.Where(l => l.Contains("Exception", StringComparison.Ordinal)).Take(3)));
    }

    /// <summary>
    /// Signs in again once the worker is set aside: the test cannot play Keycloak through it. It is back at the next
    /// page.
    /// </summary>
    public async Task SignInAgain(StubUser user)
    {
        await Page.EvaluateAsync("async () => { await (await navigator.serviceWorker.getRegistration())?.unregister(); }");
        await Page.Visit("/offline");
        await SignIn(user);
    }

    private void Report(bool isError, string text)
    {
        if (isError && !_cut && !ExpectErrors)
        {
            _errors.Enqueue(text);
        }
    }

    /// <summary>
    /// Opens the home page and plays the Keycloak login: where the application redirects to the
    /// authorisation endpoint, the browser is sent straight back with a code. Playwright does not
    /// intercept the target of a redirect, so the application's answer is rewritten instead.
    /// </summary>
    public async Task SignIn(StubUser user)
    {
        var home = App.Url.ToString();
        await Context.RouteAsync(home, async route =>
        {
            var answer = await route.FetchAsync(new() { MaxRedirects = 0 });
            var headers = new Dictionary<string, string>(answer.Headers);
            if (headers.TryGetValue("location", out var location) && location.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), StringComparison.Ordinal))
            {
                var query = QueryHelpers.ParseQuery(new Uri(location).Query);
                var code = App.Idp.IssueCode(user, query["nonce"]!, query["code_challenge"]!);
                headers["location"] = $"{query["redirect_uri"]}?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(query["state"]!)}";
            }

            await route.FulfillAsync(new() { Response = answer, Headers = headers });
        });
        await Page.Visit(home);
        await Context.UnrouteAsync(home);
    }
}
