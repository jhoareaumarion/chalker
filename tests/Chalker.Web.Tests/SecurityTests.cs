using System.Net;
using System.Text.RegularExpressions;
using Chalker.Web.Auth;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #22: nothing in Chalker is reachable without signing in.
public class SecurityTests(PostgresServer postgres) : IAsyncLifetime
{
    /// <summary>
    /// The routes reachable without a session: the error pages and the privacy page. This list is the single reviewed definition
    /// of what is public (with the OIDC callbacks and the static files, which are not routes).
    /// </summary>
    private static readonly HashSet<string> PublicRoutes =
    [
        "/error/{status:int:range(400,599)}",
        "/error/signin-unavailable",
        "/error/access-denied",
        "/offline",
        "/privacy",
        "/profile/reset/done",
    ];

    /// <summary>
    /// The routes of the app (#1149), which exist only with their setting, on here: an access token opens them, never the
    /// cookie. The last one is any other address under <c>/api</c>.
    /// </summary>
    private static readonly HashSet<string> ApiRoutes =
    [
        "/api/v1/me",
        "/api/v1/export",
        "/api/v1/export/wearable-records",
        "/api/v1/backups",
        "/api/v1/backups/{id:guid}",
        "/api/v1/switch",
        "/api/v1/athlete",
        "/api/v1/apps/{brand}/sign-in",
        "/api/v1/apps/{brand}/token",
        "/api/v1/apps/withings/renewal",
        "/api/{**path}",
    ];

    /// <summary>The one address under <c>/api</c> without a token: a browser comes back to it from Polar or Withings (ADR 0069). GET and HEAD only.</summary>
    private const string BrandReturn = "/api/v1/apps/{brand}/return";

    private readonly ChalkerFactory _app = new ThrowingChalkerFactory(postgres) { Settings = { ["Chalker:Api:Audience"] = "chalker-api", ["Chalker:Backups:Path"] = "/no-such-volume" } };

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Every_route_outside_the_public_list_redirects_to_sign_in_or_answers_401_to_htmx()
    {
        var routes = Routes();
        Assert.Superset(PublicRoutes, routes.Select(r => r.Pattern).ToHashSet());

        foreach (var (pattern, path) in routes.Where(r => IsPage(r.Pattern)))
        {
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
            {
                var page = await Send(_app.CreateBrowser(), method, path);
                Assert.True(page.StatusCode == HttpStatusCode.Redirect, $"{method} {pattern} answered {(int)page.StatusCode} without a session");
                Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), page.Headers.Location!.ToString(), StringComparison.Ordinal);

                var fragment = await Send(_app.CreateBrowser(), method, path, htmx: true);
                Assert.True(fragment.StatusCode == HttpStatusCode.Unauthorized, $"htmx {method} {pattern} answered {(int)fragment.StatusCode} without a session");
            }
        }
    }

    [Fact]
    public async Task The_routes_of_the_app_answer_401_without_a_token_even_with_the_cookie()
    {
        var routes = Routes().Where(r => r.Pattern.StartsWith("/api", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal([.. ApiRoutes, BrandReturn], routes.Select(r => r.Pattern).ToHashSet());

        foreach (var browser in new[] { _app.CreateBrowser(), await _app.SignedInBrowser(StubUser.Member()) })
        {
            foreach (var (pattern, path) in routes)
            {
                foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Delete }.Where(m => pattern != BrandReturn || m != HttpMethod.Get))
                {
                    var response = await Send(browser, method, path);
                    Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {pattern} answered {(int)response.StatusCode} without a token");
                }
            }
        }
    }

    [Fact]
    public async Task A_token_of_the_app_opens_no_page()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var app = _app.CreateBrowser();
        app.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(), "chalker-api"));
        Assert.Equal(HttpStatusCode.OK, (await app.Get("/api/v1/me")).StatusCode);

        foreach (var (pattern, path) in Routes().Where(r => IsPage(r.Pattern)))
        {
            var page = await app.Get(path);
            Assert.True(page.StatusCode == HttpStatusCode.Redirect, $"GET {pattern} answered {(int)page.StatusCode} to a token");
            Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), page.Headers.Location!.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_OIDC_callbacks_serve_no_content_without_a_flow_in_progress()
    {
        var browser = _app.CreateBrowser();

        Assert.Equal("/error/400", (await browser.Get("/signin-oidc")).Headers.Location!.OriginalString);
        var signedOut = await browser.Get("/signout-callback-oidc");
        Assert.True(signedOut.StatusCode == HttpStatusCode.Redirect || (await Body(signedOut)).Length == 0);
    }

    [Fact]
    public async Task Static_files_are_only_stylesheets_fonts_icons_licences_the_manifest_and_the_first_party_scripts()
    {
        var webRoot = _app.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var files = Directory.GetFiles(webRoot, "*", SearchOption.AllDirectories);

        var extensions = files.Select(Path.GetExtension).ToHashSet();

        Assert.Subset(new HashSet<string?> { ".css", ".woff2", ".svg", ".png", ".webmanifest", ".txt", ".js" }, extensions);
        // Architecture rule 3: vendored htmx, the first-party scripts and the service worker (ADR 0027), nothing else.
        Assert.Equal(["assets/account.js", "assets/chalker.js", "assets/htmx/htmx.min.js", "assets/movement-picker.js", "assets/offline.js", "assets/outbox.js", "assets/run.js", "assets/session-form.js", "assets/sessions.js", "assets/skills.js", "assets/steps-edit.js", "assets/steps-sets.js", "assets/steps.js", "assets/wheel.js", "sw.js"], files.Where(f => f.EndsWith(".js", StringComparison.Ordinal)).Select(f => Path.GetRelativePath(webRoot, f).Replace('\\', '/')).Order(StringComparer.Ordinal));
        // The service worker keeps every script, or a page opened without a network would miss one.
        var worker = File.ReadAllText(Path.Combine(webRoot, "sw.js"));
        Assert.All(files.Where(f => f.EndsWith(".js", StringComparison.Ordinal) && !f.EndsWith("sw.js", StringComparison.Ordinal)),
            f => Assert.Contains($"'/{Path.GetRelativePath(webRoot, f).Replace('\\', '/')}'", worker, StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await _app.CreateBrowser().Get("/css/chalker.css")).StatusCode);
    }

    [Theory]
    [InlineData("/error/404")]
    [InlineData("/error/500")]
    [InlineData("/error/signin-unavailable")]
    [InlineData("/error/access-denied")]
    [InlineData("/offline")]
    [InlineData("/profile/reset/done")]
    public async Task Error_pages_show_the_same_fixed_text_to_everyone(string path)
    {
        var anonymous = await Body(await _app.CreateBrowser().Get(path));
        var signedIn = await Body(await (await _app.SignedInBrowser(StubUser.Member(name: "Enzo Muzart"))).Get(path));

        Assert.Equal(WithoutAntiforgery(anonymous), WithoutAntiforgery(signedIn));
        Assert.DoesNotContain("Enzo", signedIn, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_page_refuses_a_post_without_a_valid_antiforgery_token_with_403()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");

        foreach (var (pattern, path) in Routes().Where(r => IsPage(r.Pattern)))
        {
            var missing = await browser.Post(path, antiforgeryToken: null);
            Assert.True(missing.StatusCode == HttpStatusCode.Forbidden, $"POST {pattern} without a token answered {(int)missing.StatusCode}");

            var forged = await browser.Post(path, "forged-token");
            Assert.True(forged.StatusCode == HttpStatusCode.Forbidden, $"POST {pattern} with a forged token answered {(int)forged.StatusCode}");
        }
    }

    [Fact]
    public async Task A_cross_site_post_is_refused_with_403_even_with_a_token()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/signout", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token)]),
        };
        request.Headers.Add("Sec-Fetch-Site", "cross-site");
        request.Headers.Add("Origin", "https://evil.example");

        var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/", false)]
    [InlineData("/", true)]
    [InlineData("/profile", true)]
    [InlineData("/css/chalker.css", false)]
    [InlineData("/error/404", false)]
    [InlineData("/no-such-page", false)]
    public async Task Responses_carry_the_security_headers(string path, bool signedIn)
    {
        var browser = signedIn ? await _app.SignedInBrowser(StubUser.Member()) : _app.CreateBrowser();

        var response = await browser.Get(path);

        Assert.StartsWith("max-age=", Header(response, "Strict-Transport-Security"), StringComparison.Ordinal);
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
        var csp = Header(response, "Content-Security-Policy");
        Assert.Contains("script-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("form-action 'self' https://idp.test", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pages_contain_no_inline_script_or_style()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        foreach (var path in new[] { "/", "/sessions", "/skills", "/profile", "/error/404", "/error/access-denied", "/error/signin-unavailable" })
        {
            var page = await (await browser.Get(path)).ReadHtml();
            Assert.All(page.QuerySelectorAll("script"), s => Assert.True(s.HasAttribute("src") && s.TextContent.Trim().Length == 0, path));
            Assert.Empty(page.QuerySelectorAll("style, [style]"));
            Assert.DoesNotContain(page.All, e => e.Attributes.Any(a => a.Name.StartsWith("on", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task An_error_response_shows_no_stack_trace_SQL_or_token()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get(ThrowingChalkerFactory.Path);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await Body(response);
        Assert.DoesNotContain("SELECT", body, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJ", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", body, StringComparison.Ordinal);
        Assert.DoesNotContain(" at Chalker", body, StringComparison.Ordinal);
        Assert.Equal("Erreur inattendue", (await response.ReadHtml()).QuerySelector("h1")!.TextContent);
    }

    [Fact]
    public async Task Logs_contain_no_token_session_identifier_or_secret()
    {
        var browser = _app.CreateBrowser();
        var callback = await _app.SignIn(browser, StubUser.Member());
        var sessionCookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(Authentication.CookieName + "=", StringComparison.Ordinal)).Split(';')[0].Split('=', 2)[1];
        await browser.Get("/profile");
        await browser.Post("/signout", await browser.AntiforgeryToken("/profile"));

        var logs = _app.Logs.Lines.ToList();

        Assert.Contains(logs, l => l.Contains("Chalker.Request", StringComparison.Ordinal) && l.Contains("GET /profile answered 200", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("eyJ", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains(sessionCookie, StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("client-secret", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("stub-access-token", StringComparison.Ordinal) || l.Contains("stub-refresh-token", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("code=", StringComparison.Ordinal) || l.Contains("state=", StringComparison.Ordinal));
    }

    private static bool IsPage(string pattern) => !PublicRoutes.Contains(pattern) && !ApiRoutes.Contains(pattern) && pattern != BrandReturn;

    private List<(string Pattern, string Path)> Routes() =>
        _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/'))
            .Distinct()
            .Select(pattern => (pattern, Regex.Replace(pattern, @"\{[^}]+\}", Sample)))
            .ToList();

    /// <summary>A value the parameter's constraint accepts: a number, the first choice of a list (<c>regex(^(a|b)$)</c>, #862), or a Guid.</summary>
    private static string Sample(Match parameter) =>
        parameter.Value.Contains(":int", StringComparison.Ordinal) ? "404"
        : Regex.Match(parameter.Value, @"regex\(\^\((\w+)\|") is { Success: true } choice ? choice.Groups[1].Value
        : Guid.NewGuid().ToString();

    private static Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, bool htmx = false)
    {
        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (method == HttpMethod.Post)
        {
            request.Content = new FormUrlEncodedContent([]);
        }

        if (htmx)
        {
            request.Headers.Add("HX-Request", "true");
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "";

    private static Task<string> Body(HttpResponseMessage response) => response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private static string WithoutAntiforgery(string html) => Regex.Replace(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"[^\"]*\"", "");

    /// <summary>Adds, after the application's own routes, a path that throws an exception full of secrets.</summary>
    private sealed class ThrowingChalkerFactory(PostgresServer postgres) : ChalkerFactory(postgres)
    {
        public const string Path = "/test/throw";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(s => s.AddSingleton<IStartupFilter, Thrower>());
        }

        private sealed class Thrower : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                next(app);
                app.Use((HttpContext context, RequestDelegate _) => context.Request.Path == Path
                    ? throw new InvalidOperationException("SELECT password FROM athletes; token eyJhbGciOiJSUzI1NiJ9.secret")
                    : Task.CompletedTask);
            };
        }
    }
}

public class RateLimitTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres) { Settings = { ["Chalker:RateLimit:RequestsPerSecond"] = "20" } };

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task More_than_20_requests_per_second_from_one_client_get_429()
    {
        var browser = _app.CreateBrowser();

        var statuses = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => browser.Get("/css/tokens.css")));

        Assert.Contains(statuses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Contains(statuses, r => r.StatusCode == HttpStatusCode.TooManyRequests);
    }
}
