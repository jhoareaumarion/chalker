using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #215, ADR 0027: an athlete turns notifications on and off, device by device.
public sealed partial class NotificationTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Phone = "https://fcm.googleapis.com/fcm/send/phone";

    // The keys of a device, as a browser makes them, and the server's VAPID pair.
    private static readonly ECDiffieHellman Device = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private static readonly byte[] DevicePoint = Point(Device.ExportParameters(false).Q);
    private static readonly byte[] Secret = RandomNumberGenerator.GetBytes(16);
    private static readonly ECParameters Vapid = ECDsa.Create(ECCurve.NamedCurves.nistP256).ExportParameters(true);
    private static readonly string P256dh = Base64Url.EncodeToString(DevicePoint);
    private static readonly string Auth = Base64Url.EncodeToString(Secret);

    private readonly PushStub _push = new();

    private readonly ChalkerFactory _app = new(postgres);

    public async ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Push:PublicKey"] = Base64Url.EncodeToString(Point(Vapid.Q));
        _app.Settings["Chalker:Push:PrivateKey"] = Base64Url.EncodeToString(Vapid.D!);
        _app.PushService = _push;
        // The reminder tests move the clock a day or two ahead (#249).
        _app.Settings["Chalker:Auth:SessionLifetime"] = "7.00:00:00";
        await _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _push.Dispose();
    }

    [Fact]
    public async Task A_device_is_subscribed_once_and_listed_on_its_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var first = await Subscribe(browser, Phone);
        await Subscribe(browser, Phone);

        Assert.Equal("/profile/notifications", first.Headers.Location!.OriginalString);
        var page = await (await browser.Get("/profile/notifications")).ReadHtml();
        Assert.Equal(Base64Url.EncodeToString(Point(Vapid.Q)), page.QuerySelector("#push")!.GetAttribute("data-public-key"));
        Assert.Equal(Phone, Assert.Single(page.QuerySelectorAll("[data-push-endpoint]")).GetAttribute("data-push-endpoint"));
    }

    [Fact]
    public async Task A_new_subscription_replaces_the_one_the_browser_dropped()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        await Subscribe(browser, Phone + "-2", replaces: Phone);

        Assert.Equal([Phone + "-2"], await Endpoints());
    }

    [Theory]
    [InlineData("https://example.com/push")]
    [InlineData("http://fcm.googleapis.com/fcm/send/x")]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/x")]
    [InlineData("https://user@fcm.googleapis.com/fcm/send/x")]
    [InlineData("https://fcm.googleapis.com.example.com/x")]
    [InlineData("https://evilpush.apple.com/x")]
    [InlineData("https://127.0.0.1/x")]
    public async Task Only_addresses_of_known_push_services_are_kept(string endpoint)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Subscribe(browser, endpoint);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await Endpoints());
    }

    [Theory]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/x")]
    [InlineData("https://web.push.apple.com/x")]
    [InlineData("https://db5p.notify.windows.com/w/?token=x")]
    public void The_other_push_services_are_accepted(string endpoint) =>
        Assert.NotNull(DeviceSubscription.Create(endpoint, P256dh, Auth, DateTimeOffset.UtcNow));

    [Fact]
    public async Task Turning_off_removes_the_device()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        await browser.Post("/profile/notifications?handler=Unsubscribe", await browser.AntiforgeryToken("/profile"), ("endpoint", Phone));

        Assert.Empty(await Endpoints());
    }

    [Fact]
    public async Task Signing_out_removes_the_device_signed_out_from()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        await Subscribe(browser, Phone + "-laptop");

        await browser.Post("/signout", await browser.AntiforgeryToken("/profile"), ("pushEndpoint", Phone));

        Assert.Equal([Phone + "-laptop"], await Endpoints());
    }

    [Fact]
    public async Task An_athlete_never_sees_or_removes_anothers_device()
    {
        var owner = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(owner, Phone);
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Ada"));

        var page = await (await other.Get("/profile/notifications")).ReadHtml();
        await other.Post("/profile/notifications?handler=Unsubscribe", await other.AntiforgeryToken("/profile"), ("endpoint", Phone));
        await other.Post("/signout", await other.AntiforgeryToken("/profile"), ("pushEndpoint", Phone));

        Assert.Empty(page.QuerySelectorAll("[data-push-endpoint]"));
        Assert.Equal([Phone], await Endpoints());
    }

    [Fact]
    public async Task Without_keys_no_page_offers_notifications()
    {
        await using var bare = new ChalkerFactory(postgres);
        await bare.InitializeAsync();
        var browser = await bare.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();
        var response = await Subscribe(browser, Phone);

        Assert.Null(page.QuerySelector("a[href='/profile/notifications']"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/profile/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_service_worker_is_served_without_signing_in_and_is_revalidated()
    {
        var response = await _app.CreateBrowser().Get("/sw.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_test_notification_reaches_every_device_encrypted_and_in_French()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        await Subscribe(browser, Phone + "-laptop");

        var sent = await Test(browser);

        Assert.Equal("/profile/notifications?tested=Sent", sent.Headers.Location!.OriginalString);
        Assert.Equal([Phone, Phone + "-laptop"], _push.Requests.Select(r => r.Uri).Order());
        var (_, authorization, body) = _push.Requests.First();
        Assert.StartsWith("vapid t=", authorization, StringComparison.Ordinal);
        var notification = JsonElement.Parse(Decrypt(body));
        Assert.Equal("Chalker", notification.GetProperty("title").GetString());
        Assert.Equal("Les notifications fonctionnent.", notification.GetProperty("body").GetString());
        Assert.Equal("/profile", notification.GetProperty("url").GetString());
        var page = await (await browser.Get("/profile/notifications?tested=Sent")).ReadHtml();
        Assert.Equal("Notification de test envoyée.", page.QuerySelector(".alert[role=status]")!.TextContent.Trim());
    }

    [Fact]
    public async Task The_test_reaches_only_the_athletes_own_devices()
    {
        await Subscribe(await _app.SignedInBrowser(StubUser.Member()), Phone);
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Ada"));

        await Test(other);

        Assert.Empty(_push.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task A_device_the_push_service_no_longer_knows_is_deleted(HttpStatusCode answer)
    {
        _push.Answer = answer;
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        var sent = await Test(browser);

        Assert.Equal("/profile/notifications?tested=Gone", sent.Headers.Location!.OriginalString);
        Assert.Empty(await Endpoints());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Redirect)]
    [InlineData(null)]
    public async Task A_push_service_that_fails_shows_a_message_and_logs_no_secret(HttpStatusCode? answer)
    {
        _push.Answer = answer;
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        var sent = await Test(browser);

        Assert.Equal("/profile/notifications?tested=Failed", sent.Headers.Location!.OriginalString);
        Assert.Equal([Phone], await Endpoints());
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Notification not sent", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains(Phone, StringComparison.Ordinal) || l.Contains(P256dh, StringComparison.Ordinal) || l.Contains(Auth, StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_row_of_the_profile_leads_to_the_notifications_and_holds_each_state_for_the_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        var page = await (await browser.Get("/profile")).ReadHtml();

        var row = page.QuerySelector("[data-push]:has(a[href='/profile/notifications'])")!;
        Assert.Equal(["on", "off", "denied", "unsupported", "failed"], row.QuerySelectorAll("[data-push-state][hidden]").Select(s => s.GetAttribute("data-push-state")));
        Assert.Equal(Phone, row.QuerySelector("[data-push-endpoint]")!.GetAttribute("data-push-endpoint"));
    }

    private static async Task<HttpResponseMessage> Test(HttpClient browser) =>
        await browser.Post("/profile/notifications?handler=Test", await browser.AntiforgeryToken("/profile"));

    private static byte[] Point(ECPoint q) => [4, .. q.X!, .. q.Y!];

    /// <summary>What the device reads: the aes128gcm message of RFC 8291, in its one record.</summary>
    private static byte[] Decrypt(byte[] message)
    {
        var salt = message[..16];
        var serverPoint = message[21..(21 + message[20])];
        var cipher = message[(21 + message[20])..];
        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = serverPoint[1..33], Y = serverPoint[33..] },
        });
        var shared = Device.DeriveRawSecretAgreement(server.PublicKey);
        byte[] Derive(byte[] key, int length, byte[] with, params byte[][] info) =>
            HKDF.DeriveKey(HashAlgorithmName.SHA256, key, length, with, info.SelectMany(part => part).ToArray());
        var secret = Derive(shared, 32, Secret, "WebPush: info\0"u8.ToArray(), DevicePoint, serverPoint);
        var plain = new byte[cipher.Length - 16];
        using var aes = new AesGcm(Derive(secret, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray()), 16);
        aes.Decrypt(Derive(secret, 12, salt, "Content-Encoding: nonce\0"u8.ToArray()), cipher[..^16], cipher[^16..], plain);

        // The record ends with the delimiter 2, then any padding of zeros.
        return plain[..Array.LastIndexOf(plain, (byte)2)];
    }

    private static async Task<HttpResponseMessage> Subscribe(HttpClient browser, string endpoint, string replaces = "") =>
        await browser.Post("/profile/notifications?handler=Subscribe", await browser.AntiforgeryToken("/profile"),
            ("endpoint", endpoint), ("p256dh", P256dh), ("auth", Auth), ("replaces", replaces));

    /// <summary>Every athlete's rows, which only a test reads: the application's filter hides them without an athlete.</summary>
    private async Task<List<string>> Endpoints()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.PushSubscriptions.IgnoreQueryFilters().Select(s => s.Endpoint).Order().ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The push services: keeps what is posted and answers as told; a null answer is a connection that fails.</summary>
    private sealed class PushStub : HttpMessageHandler
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<(string Uri, string Authorization, byte[] Body)> _requests = new();

        public HttpStatusCode? Answer { get; set; } = HttpStatusCode.Created;

        public IReadOnlyCollection<(string Uri, string Authorization, byte[] Body)> Requests => _requests;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests.Enqueue((request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(), await request.Content!.ReadAsByteArrayAsync(cancellationToken)));
            return Answer is { } status ? new HttpResponseMessage(status) : throw new HttpRequestException("No route to " + request.RequestUri);
        }
    }
}
