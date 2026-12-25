using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #1126, ADR 0069: the server adds the secret of our application to the sign-ins of the phone, and keeps nothing.
public partial class AppRelayTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Audience = "chalker-api";
    private const string Code = "made-up-code-31ee";
    private const string RenewalToken = "made-up-renewal-token-22bb";
    private const string Proof = "made-up-proof-0123456789-abcdefghijklmnopqrstuvwxyz";

    private readonly StubBrands _brands = new();
    private readonly ChalkerFactory _app = new(postgres);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Api:Audience"] = Audience;
        _app.Settings["Chalker:Apps:Polar:ClientId"] = StubBrands.PolarId;
        _app.Settings["Chalker:Apps:Polar:ClientSecret"] = StubBrands.PolarSecret;
        _app.Settings["Chalker:Apps:Withings:ClientId"] = StubBrands.WithingsId;
        _app.Settings["Chalker:Apps:Withings:ClientSecret"] = StubBrands.WithingsSecret;
        // The most detailed logs, whatever the application says of a category in its settings.
        foreach (var category in new[] { "Default", "Microsoft", "System", "Microsoft.Hosting.Lifetime", "Microsoft.AspNetCore" })
        {
            _app.Settings["Logging:LogLevel:" + category] = "Trace";
        }

        _app.Brands = _brands;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _brands.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Polar_signs_in_with_the_request_of_its_documentation()
    {
        var phone = await Phone("a");
        var (consent, state) = await Begin(phone, "polar");

        Assert.Equal("https://flow.polar.com/oauth2/authorization", consent.GetLeftPart(UriPartial.Path));
        Assert.Equal(
            $"?response_type=code&client_id={StubBrands.PolarId}&redirect_uri=https%3A%2F%2Fchalker.test%2Fapi%2Fv1%2Fapps%2Fpolar%2Freturn&scope=accesslink.read_all&state={state}",
            consent.Query);

        var answer = await Exchange(phone, "polar", state, await SealedCode("polar", state));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.True(answer.Headers.CacheControl!.NoStore);
        Assert.Equal(
            $$"""{"accessToken":"{{StubBrands.AccessToken}}","expiresIn":31535999,"userId":"{{StubBrands.UserId}}"}""",
            await answer.Content.ReadAsStringAsync(Cancel));
        var sent = Assert.Single(_brands.Requests);
        Assert.Equal((HttpMethod.Post, "https://polarremote.com/v2/oauth2/token"), (sent.Method, sent.Url));
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{StubBrands.PolarId}:{StubBrands.PolarSecret}")), sent.Authorization);
        Assert.Equal($"grant_type=authorization_code&code={Code}&redirect_uri=https%3A%2F%2Fchalker.test%2Fapi%2Fv1%2Fapps%2Fpolar%2Freturn", sent.Body);
    }

    [Fact]
    public async Task Withings_signs_in_and_renews_with_the_requests_of_its_documentation()
    {
        var phone = await Phone("a");
        var (consent, state) = await Begin(phone, "withings");

        Assert.Equal("https://account.withings.com/oauth2_user/authorize2", consent.GetLeftPart(UriPartial.Path));
        Assert.Equal(
            $"?response_type=code&client_id={StubBrands.WithingsId}&redirect_uri=https%3A%2F%2Fchalker.test%2Fapi%2Fv1%2Fapps%2Fwithings%2Freturn&scope=user.metrics&state={state}",
            consent.Query);

        var exchanged = await Exchange(phone, "withings", state, await SealedCode("withings", state));
        var renewed = await Renew(phone, RenewalToken);

        foreach (var answer in new[] { exchanged, renewed })
        {
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal(
                $$"""{"accessToken":"{{StubBrands.AccessToken}}","expiresIn":10800,"userId":"{{StubBrands.UserId}}","scope":"user.metrics","renewalToken":"{{StubBrands.NextRenewalToken}}"}""",
                await answer.Content.ReadAsStringAsync(Cancel));
        }

        Assert.Equal(
            [
                new(HttpMethod.Post, "https://wbsapi.withings.net/v2/oauth2", null, $"action=requesttoken&client_id={StubBrands.WithingsId}&client_secret={StubBrands.WithingsSecret}&grant_type=authorization_code&code={Code}&redirect_uri=https%3A%2F%2Fchalker.test%2Fapi%2Fv1%2Fapps%2Fwithings%2Freturn"),
                new(HttpMethod.Post, "https://wbsapi.withings.net/v2/oauth2", null, $"action=requesttoken&client_id={StubBrands.WithingsId}&client_secret={StubBrands.WithingsSecret}&grant_type=refresh_token&refresh_token={RenewalToken}"),
            ],
            _brands.Requests);
    }

    [Fact]
    public async Task The_return_opens_the_app_and_nothing_else()
    {
        var (_, state) = await Begin(await Phone("a"), "polar");

        // Without a token nor a cookie: a browser brings it.
        var page = await _app.CreateBrowser().Get($"/api/v1/apps/polar/return?code={Code}&state={state}&scheme=https&next=https://evil.test");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType!.MediaType);
        Assert.True(page.Headers.CacheControl!.NoStore);
        // Its address holds the code: neither the stylesheets nor the app may be told it.
        Assert.Equal("no-referrer", Assert.Single(page.Headers.GetValues("Referrer-Policy")));
        Assert.False(page.Headers.Contains("Set-Cookie"));
        var html = await page.Content.ReadAsStringAsync(Cancel);
        var targets = Targets(html);
        Assert.Equal(2, targets.Count);
        Assert.Equal(targets[0], targets[1]);
        Assert.StartsWith($"eu.hoareaumarion.chalker:/connected?state={state}&code=", targets[0], StringComparison.Ordinal);
        Assert.DoesNotContain(Code, html, StringComparison.Ordinal);
        Assert.DoesNotContain("evil", html, StringComparison.Ordinal);
        // The rest of the site keeps its policy.
        Assert.Equal("same-origin", Assert.Single((await _app.CreateBrowser().Get("/privacy")).Headers.GetValues("Referrer-Policy")));
    }

    [Theory]
    [InlineData("error=access_denied", "denied")]
    [InlineData("error=access_denied&code=made-up-code-31ee", "denied")]
    [InlineData("error=invalid_scope", "failed")]
    [InlineData("error=%22%3E%3Cscript%3Ealert(1)%3C/script%3E", "failed")]
    [InlineData("", "failed")]
    [InlineData("code=", "failed")]
    [InlineData("code=a&code=b", "failed")]
    [InlineData("code=%22%3E%3Cscript%3E%20", "failed")]
    [InlineData("code=%C3%A9", "failed")]
    [InlineData("code=long", "failed")]
    public async Task A_return_without_a_usable_code_tells_the_app_and_ends_the_sign_in(string query, string error)
    {
        var (_, state) = await Begin(await Phone("a"), "withings");
        query = query.Replace("long", new string('a', 513), StringComparison.Ordinal);

        var html = await (await _app.CreateBrowser().Get($"/api/v1/apps/withings/return?state={state}&{query}")).Content.ReadAsStringAsync(Cancel);

        Assert.All(Targets(html), t => Assert.Equal($"eu.hoareaumarion.chalker:/connected?state={state}&error={error}", t));
        Assert.Equal(2, Targets(html).Count);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        await AssertGone($"/api/v1/apps/withings/return?state={state}&code={Code}");
    }

    [Fact]
    public async Task A_state_accepts_one_return_and_HEAD_uses_up_nothing()
    {
        var phone = await Phone("a");
        var (_, state) = await Begin(phone, "withings");
        var browser = _app.CreateBrowser();
        foreach (var path in new[] { "/api/v1/apps/withings/return", $"/api/v1/apps/withings/return?code={Code}&state={state}" })
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, path);
            Assert.Equal(HttpStatusCode.OK, (await browser.SendAsync(head, Cancel)).StatusCode);
        }

        // Nor does a return to the other brand.
        await AssertGone($"/api/v1/apps/polar/return?code={Code}&state={state}");
        var sealedCode = await SealedCode("withings", state);
        await AssertGone($"/api/v1/apps/withings/return?code=another-code&state={state}");
        await AssertGone($"/api/v1/apps/withings/return?error=access_denied&state={state}");

        // The first one still ends well, with its own code.
        Assert.Equal(HttpStatusCode.OK, (await Exchange(phone, "withings", state, sealedCode)).StatusCode);
        Assert.Contains($"code={Code}&", Assert.Single(_brands.Requests).Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("state=")]
    [InlineData("state=not-one-of-ours")]
    [InlineData("state=%22%3E%3Cscript%3Ealert(1)%3C/script%3E")]
    [InlineData("state=a&state=b")]
    public async Task A_foreign_return_opens_nothing(string state) =>
        await AssertGone($"/api/v1/apps/polar/return?code={Code}&{state}");

    [Fact]
    public async Task A_return_after_a_quarter_of_an_hour_opens_nothing()
    {
        var phone = await Phone("a");
        var (_, inTime) = await Begin(phone, "polar");
        _app.Time.Advance(RelaySignIns.Lifetime - TimeSpan.FromSeconds(1));
        await SealedCode("polar", inTime);

        var (_, late) = await Begin(phone, "polar");
        _app.Time.Advance(RelaySignIns.Lifetime);
        await AssertGone($"/api/v1/apps/polar/return?code={Code}&state={late}");
    }

    [Theory]
    [InlineData("another athlete")]
    [InlineData("another brand")]
    [InlineData("wrong proof")]
    [InlineData("the hash as the proof")]
    [InlineData("the raw code")]
    [InlineData("a code changed on the way")]
    [InlineData("the code of another sign-in")]
    [InlineData("an unknown state")]
    [InlineData("a code too old")]
    [InlineData("a sign-in too old")]
    public async Task A_sign_in_that_is_not_the_athletes_own_never_reaches_the_brand(string fault)
    {
        var (a, b) = (await Phone("a"), await Phone("b"));
        var (_, state) = await Begin(a, "polar");
        if (fault == "a sign-in too old")
        {
            _app.Time.Advance(RelaySignIns.Lifetime - TimeSpan.FromMinutes(1));
        }

        var sealedCode = await SealedCode("polar", state);
        var refused = fault switch
        {
            "another athlete" => await Exchange(b, "polar", state, sealedCode),
            "another brand" => await Exchange(a, "withings", state, sealedCode),
            "wrong proof" => await Exchange(a, "polar", state, sealedCode, Proof + "x"),
            "the hash as the proof" => await Exchange(a, "polar", state, sealedCode, Hash(Proof)),
            "the raw code" => await Exchange(a, "polar", state, Code),
            "a code changed on the way" => await Exchange(a, "polar", state, sealedCode[..^8] + (sealedCode[^8] == 'A' ? 'B' : 'A') + sealedCode[^7..]),
            "the code of another sign-in" => await ExchangeOfAnother(a, b, sealedCode),
            "an unknown state" => await Exchange(a, "polar", "not-one-of-ours", sealedCode),
            "a code too old" => await After(RelayCodes.Lifetime, () => Exchange(a, "polar", state, sealedCode)),
            _ => await After(TimeSpan.FromMinutes(1), () => Exchange(a, "polar", state, sealedCode)),
        };

        await AppApiTests.AssertError(refused, HttpStatusCode.Gone, "sign_in_gone");
        Assert.Empty(_brands.Requests);
        if (!fault.EndsWith("too old", StringComparison.Ordinal))
        {
            // Nobody else can end the sign-in of the athlete.
            Assert.Equal(HttpStatusCode.OK, (await Exchange(a, "polar", state, sealedCode)).StatusCode);
        }
    }

    [Fact]
    public async Task A_sign_in_without_its_return_never_reaches_the_brand()
    {
        var phone = await Phone("a");
        var (_, state) = await Begin(phone, "polar");
        var sealedCode = _app.Services.GetRequiredService<RelayCodes>().Seal(state, Code);

        await AppApiTests.AssertError(await Exchange(phone, "polar", state, sealedCode), HttpStatusCode.Gone, "sign_in_gone");
        Assert.Empty(_brands.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_code_reaches_the_brand_once_whatever_it_answered(bool success)
    {
        var phone = await Phone("a");
        var (_, state) = await Begin(phone, "polar");
        var sealedCode = await SealedCode("polar", state);
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _brands.Answer = async _ =>
        {
            arrived.TrySetResult();
            await go.Task.WaitAsync(TimeSpan.FromSeconds(20), Cancel);
            return success ? new(HttpStatusCode.OK) { Content = new StringContent(StubBrands.PolarTokens) } : throw new HttpRequestException("reset");
        };

        // While the brand is still thinking, then once it has answered.
        var first = Exchange(phone, "polar", state, sealedCode);
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await AppApiTests.AssertError(await Exchange(phone, "polar", state, sealedCode), HttpStatusCode.Gone, "sign_in_gone");
        go.SetResult();
        Assert.Equal(success ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, (await first).StatusCode);
        await AppApiTests.AssertError(await Exchange(phone, "polar", state, sealedCode), HttpStatusCode.Gone, "sign_in_gone");

        Assert.Single(_brands.Requests);
    }

    public static TheoryData<string, HttpStatusCode, string, HttpStatusCode, string> Answers() => new()
    {
        // Only what is known to mean a refusal is one.
        { "polar", HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""", HttpStatusCode.UnprocessableEntity, "Polar exchange failed: code refused (status 400)" },
        { "polar", HttpStatusCode.BadRequest, """{"error":"invalid_client"}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: our application refused (status 400)" },
        { "polar", HttpStatusCode.Unauthorized, """{"error":"invalid_client"}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: our application refused (status 401)" },
        { "polar", HttpStatusCode.BadRequest, """{"error":"made-up-access-token-77aa"}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: unexpected answer (status 400)" },
        { "polar", HttpStatusCode.InternalServerError, """{"error":"invalid_grant"}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: unexpected answer (status 500)" },
        { "polar", HttpStatusCode.Redirect, "", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: unexpected answer (status 302)" },
        { "polar", HttpStatusCode.OK, "<html>made-up-access-token-77aa</html>", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "polar", HttpStatusCode.OK, "[]", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "polar", HttpStatusCode.OK, """{"access_token":"made-up-access-token-77aa","expires_in":31535999}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "polar", HttpStatusCode.OK, """{"access_token":"made-up-access-token-77aa","expires_in":-1,"x_user_id":1}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "polar", HttpStatusCode.OK, """{"access_token":"\ud800","expires_in":1,"x_user_id":1}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "polar", HttpStatusCode.OK, """{"access_token":"a b","expires_in":1,"x_user_id":1}""", HttpStatusCode.ServiceUnavailable, "Polar exchange failed: malformed answer (status 200)" },
        { "withings", HttpStatusCode.OK, """{"status":304,"body":{},"error":"made-up-code-31ee"}""", HttpStatusCode.UnprocessableEntity, "Withings exchange failed: code refused (status 304)" },
        { "withings", HttpStatusCode.OK, """{"status":342,"body":{}}""", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: error of Withings (status 342)" },
        { "withings", HttpStatusCode.OK, """{"status":601,"body":{}}""", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: error of Withings (status 601)" },
        { "withings", HttpStatusCode.OK, """{"body":{}}""", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: malformed answer (status 200)" },
        { "withings", HttpStatusCode.OK, """{"status":0}""", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: malformed answer (status 200)" },
        { "withings", HttpStatusCode.OK, """{"status":0,"body":{"userid":1,"access_token":"made-up-access-token-77aa","expires_in":10800}}""", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: malformed answer (status 200)" },
        { "withings", HttpStatusCode.BadGateway, "made-up-access-token-77aa", HttpStatusCode.ServiceUnavailable, "Withings exchange failed: unexpected answer (status 502)" },
        // No status of Withings is known for a dead renewal token: that of the code is not taken for it.
        { "renewal", HttpStatusCode.OK, """{"status":304,"body":{}}""", HttpStatusCode.ServiceUnavailable, "Withings renewal failed: error of Withings (status 304)" },
        { "renewal", HttpStatusCode.OK, """{"status":0,"body":{"access_token":"made-up-access-token-77aa"}}""", HttpStatusCode.ServiceUnavailable, "Withings renewal failed: malformed answer (status 200)" },
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public async Task An_answer_without_tokens_gives_a_code_and_logs_a_number(string step, HttpStatusCode status, string body, HttpStatusCode expected, string logged)
    {
        _brands.Answers(body, status);

        var (answer, values) = await Try(await Phone("a"), step);

        await AppApiTests.AssertError(answer, expected, expected == HttpStatusCode.UnprocessableEntity ? "refused" : "brand_unavailable");
        Assert.Contains(_app.Logs.Lines, l => l.Contains(logged, StringComparison.Ordinal));
        Assert.Single(_brands.Requests);
        await AssertNowhere(values);
    }

    [Theory]
    [InlineData("polar")]
    [InlineData("withings")]
    [InlineData("renewal")]
    public async Task No_value_is_logged_nor_stored_when_all_goes_well(string step)
    {
        var (answer, values) = await Try(await Phone("a"), step);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        await AssertNowhere(values);
        // The logs are really the detailed ones, and the return is in them.
        Assert.Contains(_app.Logs.Lines, l => l.StartsWith("Trace Microsoft", StringComparison.Ordinal) || l.StartsWith("Debug Microsoft", StringComparison.Ordinal));
        if (step != "renewal")
        {
            Assert.Contains(_app.Logs.Lines, l => l.Contains("GET /api/v1/apps/{brand}/return answered 200", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("polar")]
    [InlineData("withings")]
    [InlineData("renewal")]
    public async Task A_brand_that_does_not_answer_is_left_after_10_seconds_and_not_asked_again(string step)
    {
        var phone = await Phone("a");
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _brands.Answer = async cancellation =>
        {
            arrived.TrySetResult();
            // By the clock of the machine: a relay that waits for longer fails the test, and does not hang it.
            await Task.Delay(TimeSpan.FromSeconds(20), cancellation);
            throw new InvalidOperationException();
        };

        var pending = Try(phone, step);
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        _app.Time.Advance(TimeSpan.FromSeconds(9.9));
        Assert.NotSame(pending, await Task.WhenAny(pending, Task.Delay(200, Cancel)));
        _app.Time.Advance(TimeSpan.FromSeconds(0.1));
        var (answer, values) = await pending.WaitAsync(TimeSpan.FromSeconds(30), Cancel);

        await AppApiTests.AssertError(answer, HttpStatusCode.ServiceUnavailable, "brand_unavailable");
        Assert.Contains(_app.Logs.Lines, l => l.Contains("failed: no answer in time", StringComparison.Ordinal));
        Assert.Single(_brands.Requests);
        await AssertNowhere(values);
    }

    [Theory]
    [InlineData("polar")]
    [InlineData("withings")]
    [InlineData("renewal")]
    public async Task A_brand_out_of_reach_is_not_asked_again(string step)
    {
        _brands.Answer = _ => throw new HttpRequestException("Connection refused");

        var (answer, values) = await Try(await Phone("a"), step);

        await AppApiTests.AssertError(answer, HttpStatusCode.ServiceUnavailable, "brand_unavailable");
        Assert.Single(_brands.Requests);
        await AssertNowhere(values);
    }

    [Theory]
    [InlineData("polar/sign-in", "")]
    [InlineData("polar/sign-in", "null")]
    [InlineData("polar/sign-in", "[]")]
    [InlineData("polar/sign-in", "{}")]
    [InlineData("polar/sign-in", """{"proofHash":12}""")]
    [InlineData("polar/sign-in", """{"proofHash":"made-up-proof"}""")]
    [InlineData("polar/token", """{"state":"s","code":"c"}""")]
    [InlineData("polar/token", """{"state":"s","code":"c","proof":"made-up-proof-too-short"}""")]
    [InlineData("polar/token", """{"state":"s","code":"","proof":"made-up-proof-0123456789-abcdefghijklmnopqrstuvwxyz"}""")]
    [InlineData("polar/token", """{"state":"é","code":"c","proof":"made-up-proof-0123456789-abcdefghijklmnopqrstuvwxyz"}""")]
    [InlineData("withings/renewal", """{"renewalToken":"made-up-renewal token"}""")]
    [InlineData("withings/renewal", """{"renewalToken":"made-up-renewal-token""")]
    public async Task A_body_that_is_not_what_is_asked_gets_400_and_is_not_logged(string path, string body)
    {
        var phone = await Phone("a");

        await AppApiTests.AssertError(await Post(phone, path, new StringContent(body)), HttpStatusCode.BadRequest, "bad_request");

        Assert.Empty(_brands.Requests);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("made-up-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("polar/sign-in")]
    [InlineData("polar/token")]
    [InlineData("withings/renewal")]
    public async Task A_body_over_8_KiB_gets_413(string path)
    {
        var phone = await Phone("a");

        // One byte under the limit is read, and refused for what it is.
        await AppApiTests.AssertError(await Post(phone, path, new StringContent("{}".PadRight(AppRelay.MaxBodyBytes))), HttpStatusCode.BadRequest, "bad_request");
        await AppApiTests.AssertError(await Post(phone, path, new StringContent("{}".PadRight(AppRelay.MaxBodyBytes + 1))), HttpStatusCode.RequestEntityTooLarge, "too_large");
    }

    [Fact]
    public async Task An_athlete_begins_10_sign_ins_and_30_renewals_an_hour()
    {
        var (a, b) = (await Phone("a"), await Phone("b"));
        for (var i = 0; i < 10; i++)
        {
            await Begin(a, i % 2 == 0 ? "polar" : "withings");
        }

        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await Renew(a, RenewalToken)).StatusCode);
        }

        await AppApiTests.AssertError(await Post(a, "polar/sign-in", JsonContent.Create(new { proofHash = Hash(Proof) })), HttpStatusCode.TooManyRequests, "too_many_calls");
        await AppApiTests.AssertError(await Renew(a, RenewalToken), HttpStatusCode.TooManyRequests, "too_many_calls");
        Assert.Equal(30, _brands.Requests.Count);
        await Begin(b, "polar");
        Assert.Equal(HttpStatusCode.OK, (await Renew(b, RenewalToken)).StatusCode);

        // The token of Keycloak lives by the clock of the machine, not by this one.
        _app.Time.Advance(TimeSpan.FromHours(1));
        await Begin(a, "polar");
        Assert.Equal(HttpStatusCode.OK, (await Renew(a, RenewalToken)).StatusCode);
    }

    // AppApiTests has the other tokens that are refused, address by address.
    [Theory]
    [InlineData("polar/sign-in")]
    [InlineData("polar/token")]
    [InlineData("withings/token")]
    [InlineData("withings/renewal")]
    public async Task The_cookie_of_the_site_and_an_account_outside_the_organization_are_refused(string path)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var stranger = _app.CreateBrowser();
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(new StubUser("a"), Audience));
        var (_, state) = await Begin(await Phone("a"), "polar");
        var body = new { proofHash = Hash(Proof), state, code = await SealedCode("polar", state), proof = Proof, renewalToken = RenewalToken };

        await AppApiTests.AssertError(await Post(browser, path, JsonContent.Create(body)), HttpStatusCode.Unauthorized, "invalid_token");
        await AppApiTests.AssertError(await Post(stranger, path, JsonContent.Create(body)), HttpStatusCode.Forbidden, "not_a_member");

        Assert.Empty(_brands.Requests);
    }

    [Theory]
    [InlineData("garmin/sign-in")]
    [InlineData("POLAR/sign-in")]
    [InlineData("garmin/token")]
    [InlineData("polar/renewal")]
    [InlineData("polar/return")]
    public async Task What_the_relay_does_not_have_is_404(string path) =>
        await AppApiTests.AssertError(await Post(await Phone("a"), path, JsonContent.Create(new { })), HttpStatusCode.NotFound, "not_found");

    // The client as it is configured, against a real socket: the stub of the other tests takes the place of its handler.
    [Theory]
    [InlineData("HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{0}/elsewhere\r\nContent-Length: 0\r\n\r\n")]
    [InlineData("")]
    public async Task The_client_sends_once_follows_no_redirect_and_logs_nothing(string answer)
    {
        await using var app = new ChalkerFactory(postgres) { Migrate = false, Settings = { ["Logging:LogLevel:Default"] = "Trace", ["Logging:LogLevel:System"] = "Trace" } };
        await app.InitializeAsync();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var received = new List<string>();
        var server = Task.Run(async () =>
        {
            while (true)
            {
                using var connection = await listener.AcceptTcpClientAsync(Cancel);
                var buffer = new byte[4096];
                var length = await connection.GetStream().ReadAsync(buffer, Cancel);
                received.Add(Encoding.ASCII.GetString(buffer, 0, length));
                await connection.GetStream().WriteAsync(Encoding.ASCII.GetBytes(answer.Replace("{0}", port.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)), Cancel);
            }
        }, Cancel);

        var client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(RelayClient));
        using var content = new FormUrlEncodedContent([new("code", Code)]);
        var sending = client.PostAsync(new Uri($"http://127.0.0.1:{port}/made-up-path"), content, Cancel);
        if (answer.Length > 0)
        {
            Assert.Equal(HttpStatusCode.Redirect, (await sending).StatusCode);
        }
        else
        {
            await Assert.ThrowsAsync<HttpRequestException>(() => sending);
        }

        await Task.Delay(200, Cancel);
        listener.Stop();
        await Assert.ThrowsAnyAsync<Exception>(() => server);
        Assert.DoesNotContain("traceparent", Assert.Single(received), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(app.Logs.Lines, l => l.Contains("made-up-", StringComparison.Ordinal) || l.Contains(port.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    /// <summary>A whole sign-in, or a renewal, with every value that went through it.</summary>
    private async Task<(HttpResponseMessage Answer, string[] Values)> Try(HttpClient phone, string step)
    {
        string[] always =
        [
            StubBrands.PolarSecret, StubBrands.WithingsSecret, Convert.ToBase64String(Encoding.UTF8.GetBytes($"{StubBrands.PolarId}:{StubBrands.PolarSecret}")),
            StubBrands.AccessToken, StubBrands.NextRenewalToken, StubBrands.UserId, Code, RenewalToken, Proof, Hash(Proof),
            phone.DefaultRequestHeaders.Authorization!.Parameter!,
        ];
        if (step == "renewal")
        {
            return (await Renew(phone, RenewalToken), always);
        }

        var (_, state) = await Begin(phone, step);
        var sealedCode = await SealedCode(step, state);
        return (await Exchange(phone, step, state, sealedCode), [.. always, state, sealedCode]);
    }

    /// <summary>None of the values is in a log line, nor in any row of any table.</summary>
    private async Task AssertNowhere(string[] values)
    {
        foreach (var value in values)
        {
            Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains(value, StringComparison.Ordinal));
        }

        await using var source = NpgsqlDataSource.Create(_app.Services.GetRequiredService<ChalkerSettings>().Database.ConnectionString);
        var tables = new List<string>();
        await using (var list = source.CreateCommand("select format('%I.%I', schemaname, tablename) from pg_tables where schemaname not in ('pg_catalog', 'information_schema')"))
        await using (var reader = await list.ExecuteReaderAsync(Cancel))
        {
            while (await reader.ReadAsync(Cancel))
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.NotEmpty(tables);
        foreach (var table in tables)
        {
            await using var find = source.CreateCommand($"select count(*) from {table} t where exists (select from unnest($1::text[]) v where strpos(t::text, v) > 0)");
            find.Parameters.AddWithValue(values);
            Assert.True(await find.ExecuteScalarAsync(Cancel) is 0L, table);
        }
    }

    private async Task AssertGone(string path)
    {
        var page = await _app.CreateBrowser().Get(path);
        var html = await page.Content.ReadAsStringAsync(Cancel);

        Assert.Equal(HttpStatusCode.Gone, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-referrer", Assert.Single(page.Headers.GetValues("Referrer-Policy")));
        Assert.Contains("Cette connexion est termin", html, StringComparison.Ordinal);
        Assert.Empty(Targets(html));
        Assert.DoesNotContain("eu.hoareaumarion", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<HttpResponseMessage> ExchangeOfAnother(HttpClient a, HttpClient b, string sealedCode)
    {
        // The other member has a sign-in of their own, returned, and slips the code of the athlete into it.
        var (_, own) = await Begin(b, "polar");
        await SealedCode("polar", own);
        Assert.NotNull(a);
        return await Exchange(b, "polar", own, sealedCode);
    }

    private async Task<HttpResponseMessage> After(TimeSpan wait, Func<Task<HttpResponseMessage>> then)
    {
        _app.Time.Advance(wait);
        return await then();
    }

    private async Task<HttpClient> Phone(string subject)
    {
        await _app.SignedInBrowser(StubUser.Member(subject));
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(subject), Audience));
        return phone;
    }

    private static async Task<(Uri Consent, string State)> Begin(HttpClient phone, string brand)
    {
        var response = await Post(phone, $"{brand}/sign-in", JsonContent.Create(new { proofHash = Hash(Proof) }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel));
        return (new(body.GetProperty("consentUrl").GetString()!), body.GetProperty("state").GetString()!);
    }

    /// <summary>The return of the brand, in the browser; what it gives to the app.</summary>
    private async Task<string> SealedCode(string brand, string state)
    {
        var page = await _app.CreateBrowser().Get($"/api/v1/apps/{brand}/return?code={Code}&state={state}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(Targets(await page.Content.ReadAsStringAsync(Cancel))[0]).Query);
        Assert.Equal(state, query["state"]);
        return query["code"]!;
    }

    private static Task<HttpResponseMessage> Exchange(HttpClient phone, string brand, string state, string code, string proof = Proof) =>
        Post(phone, $"{brand}/token", JsonContent.Create(new { state, code, proof }));

    private static Task<HttpResponseMessage> Renew(HttpClient phone, string renewalToken) =>
        Post(phone, "withings/renewal", JsonContent.Create(new { renewalToken }));

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, HttpContent body) =>
        client.PostAsync(new Uri("/api/v1/apps/" + path, UriKind.Relative), body, Cancel);

    private static string Hash(string proof) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(proof)));

    /// <summary>Where the page leads by itself, then by its button.</summary>
    private static List<string> Targets(string html) =>
        [.. Target().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))];

    [GeneratedRegex("""(?:content="0;url=|<a [^>]*href=")([^"]*)["]""")]
    private static partial Regex Target();
}

// Without its application a brand does not exist; without any, the server is as before.
public class AppRelayOffTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly string[] Addresses = ["withings/sign-in", "withings/token", "withings/renewal", "polar/sign-in"];

    private readonly ChalkerFactory _app = new(postgres)
    {
        Settings =
        {
            ["Chalker:Api:Audience"] = "chalker-api",
            ["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl,
            ["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key,
        },
    };

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_address_of_a_brand_without_its_application_answers_404(bool polar)
    {
        if (polar)
        {
            _app.Settings["Chalker:Apps:Polar:ClientId"] = StubBrands.PolarId;
            _app.Settings["Chalker:Apps:Polar:ClientSecret"] = StubBrands.PolarSecret;
            _app.Settings["Chalker:Apps:ReturnScheme"] = "eu.hoareaumarion.chalker.test";
        }

        await _app.SignedInBrowser(StubUser.Member());
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(), "chalker-api"));
        using var body = JsonContent.Create(new { proofHash = new string('A', 43) });
        foreach (var path in Addresses.Take(polar ? 3 : 4))
        {
            var answer = await phone.PostAsync(new Uri("/api/v1/apps/" + path, UriKind.Relative), body, TestContext.Current.CancellationToken);
            await AppApiTests.AssertError(answer, HttpStatusCode.NotFound, "not_found");
        }

        await AppApiTests.AssertError(await _app.CreateBrowser().Get("/api/v1/apps/withings/return?code=a&state=b"), HttpStatusCode.NotFound, "not_found");
        using var head = new HttpRequestMessage(HttpMethod.Head, "/api/v1/apps/withings/return");
        Assert.Equal(HttpStatusCode.NotFound, (await _app.CreateBrowser().SendAsync(head, TestContext.Current.CancellationToken)).StatusCode);

        if (polar)
        {
            // The scheme of « Chalker test » comes from the setting.
            var begun = await phone.PostAsync(new Uri("/api/v1/apps/polar/sign-in", UriKind.Relative), body, TestContext.Current.CancellationToken);
            var state = JsonElement.Parse(await begun.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).GetProperty("state").GetString();
            var page = await _app.CreateBrowser().Get($"/api/v1/apps/polar/return?error=access_denied&state={state}");
            Assert.Contains($"\"eu.hoareaumarion.chalker.test:/connected?state={state}&amp;error=denied\"", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
    }
}
