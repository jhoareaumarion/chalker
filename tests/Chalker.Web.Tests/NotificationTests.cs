using System.Buffers.Text;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #215, ADR 0027: an athlete turns notifications on and off, device by device.
public sealed class NotificationTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Phone = "https://fcm.googleapis.com/fcm/send/phone";

    private static readonly string P256dh = Base64Url.EncodeToString([4, .. new byte[64]]);
    private static readonly string Auth = Base64Url.EncodeToString(new byte[16]);

    private readonly ChalkerFactory _app = new(postgres);

    public async ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Push:PublicKey"] = P256dh;
        _app.Settings["Chalker:Push:PrivateKey"] = Base64Url.EncodeToString(new byte[32]);
        await _app.InitializeAsync();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_device_is_subscribed_once_and_listed_on_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var first = await Subscribe(browser, Phone);
        await Subscribe(browser, Phone);

        Assert.Equal("/profile", first.Headers.Location!.OriginalString);
        var page = await (await browser.Get("/profile")).ReadHtml();
        Assert.Equal(P256dh, page.QuerySelector("#push")!.GetAttribute("data-public-key"));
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

        await browser.Post("/profile?handler=Unsubscribe", await browser.AntiforgeryToken("/profile"), ("endpoint", Phone));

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

        var page = await (await other.Get("/profile")).ReadHtml();
        await other.Post("/profile?handler=Unsubscribe", await other.AntiforgeryToken("/profile"), ("endpoint", Phone));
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

        Assert.Null(page.QuerySelector("#push"));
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

    private static async Task<HttpResponseMessage> Subscribe(HttpClient browser, string endpoint, string replaces = "") =>
        await browser.Post("/profile?handler=Subscribe", await browser.AntiforgeryToken("/profile"),
            ("endpoint", endpoint), ("p256dh", P256dh), ("auth", Auth), ("replaces", replaces));

    /// <summary>Every athlete's rows, which only a test reads: the application's filter hides them without an athlete.</summary>
    private async Task<List<string>> Endpoints()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.PushSubscriptions.IgnoreQueryFilters().Select(s => s.Endpoint).Order().ToListAsync(TestContext.Current.CancellationToken);
    }
}
