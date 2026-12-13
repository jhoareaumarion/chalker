using System.Globalization;
using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #269: a run that waited on the phone is confirmed by a notification once the server has it.
public sealed partial class NotificationTests
{
    [Fact]
    public async Task A_run_sent_later_is_confirmed_by_a_notification_and_one_sent_at_once_is_not()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);

        Assert.Equal(HttpStatusCode.NoContent, (await SendRun(browser, queued: false)).StatusCode);
        var later = await SendRun(browser, queued: true);
        Assert.Equal(HttpStatusCode.NoContent, later.StatusCode);
        // Sent once the answer has gone.
        for (var i = 0; i < 50 && _push.Requests.Count == 0; i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        var notification = Assert.Single(Sent());
        Assert.Equal("Séance synchronisée", notification.GetProperty("title").GetString());
        Assert.Equal(Assert.Single(later.Headers.GetValues("Chalker-Location")), notification.GetProperty("url").GetString());
    }

    /// <summary>Plans a session, then validates its run as the outbox does.</summary>
    private async Task<HttpResponseMessage> SendRun(HttpClient browser, bool queued)
    {
        var at = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).AddMinutes(1);
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Mobilité"));
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var version = (await (await browser.Get(run)).ReadHtml()).QuerySelector("input[name=version]")!.GetAttribute("value")!;

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(run, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", await browser.AntiforgeryToken(run)), new("Operation", Guid.NewGuid().ToString()),
                new("version", version), new("results[0].Step", "0"),
            ]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        if (queued)
        {
            request.Headers.Add("Chalker-Queued", "1");
        }

        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
