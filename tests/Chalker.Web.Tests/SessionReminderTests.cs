using System.Globalization;
using System.Net;
using System.Text.Json;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Tests;

// #249, ADR 0031: an athlete is reminded of a planned session, then to complete it.
public sealed partial class NotificationTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    /// <summary>Tomorrow, so that the time of the plan is always ahead of the application's clock.</summary>
    private DateTime PlanTime => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).Date.AddDays(1).AddHours(12);

    [Fact]
    public async Task A_plan_is_reminded_an_hour_before_and_an_hour_after_each_once()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var start = PlanTime;
        var id = Html.SessionId(await PlanSession(browser, start));
        // The reminder opens the list at the card of the plan.
        var card = $"/sessions#session-{id}";

        await RemindAt(start.AddMinutes(-61));
        Assert.Empty(_push.Requests);

        await RemindAt(start.AddMinutes(-60));
        await RemindAt(start.AddMinutes(-59));
        var before = Sent().Single();
        Assert.Equal("Séance prévue à 12:00", before.GetProperty("title").GetString());
        Assert.Equal(card, before.GetProperty("url").GetString());

        await RemindAt(start.AddMinutes(59));
        Assert.Single(_push.Requests);

        await RemindAt(start.AddMinutes(60));
        await RemindAt(start.AddMinutes(61));
        var after = Sent().Last();
        Assert.Equal(2, _push.Requests.Count);
        Assert.Contains(before.GetProperty("body").GetString(), Bodies("Before"));
        Assert.Contains(after.GetProperty("body").GetString(), Bodies("After"));
        Assert.Equal($"/sessions/{id}/edit", after.GetProperty("url").GetString());
    }

    // #1139
    [Theory]
    [InlineData("switched_at = now()")]
    [InlineData("read_only_from = '2020-01-01'")]
    public async Task Nothing_is_reminded_while_the_site_is_read_only(string closed)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var start = PlanTime;
        await PlanSession(browser, start);
        await Athletes(closed);

        await RemindAt(start.AddMinutes(-60));
        await RemindAt(start.AddMinutes(60));

        Assert.Empty(_push.Requests);
    }

    /// <summary>Sets columns of every athlete.</summary>
    private async Task Athletes(string columns)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(string.Create(CultureInfo.InvariantCulture, $"update athletes set {columns}"), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_plan_moved_to_another_time_is_reminded_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        // Reminded the evening before, while the plan can still be moved: on its day, saving validates it.
        var start = PlanTime.Date.AddDays(1).AddMinutes(30);
        var card = await PlanSession(browser, start);
        await RemindAt(start.AddMinutes(-45));

        var moved = await browser.Post(Html.EditPath(card), await browser.AntiforgeryToken("/sessions/new"), PlanFields(start.AddHours(15)));
        Assert.Equal(HttpStatusCode.Redirect, moved.StatusCode);
        await RemindAt(start.AddHours(14.5));

        Assert.Equal(["Séance prévue à 00:30", "Séance prévue à 15:30"], Sent().Select(n => n.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task A_session_that_is_done_reminds_nobody()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var start = PlanTime;
        var card = await PlanSession(browser, start);

        // On its day and after its time, saving validates the plan.
        _app.Time.SetUtcNow(Instant(start.AddMinutes(30)));
        var saved = await browser.Post(Html.EditPath(card), await browser.AntiforgeryToken("/sessions/new"), PlanFields(start));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await RemindAt(start.AddHours(1));

        Assert.Empty(_push.Requests);
    }

    [Fact]
    public async Task A_reminder_long_overdue_is_not_sent()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var start = PlanTime;
        await PlanSession(browser, start);

        await RemindAt(start.AddHours(13));

        Assert.Empty(_push.Requests);
    }

    [Fact]
    public async Task A_plan_reminds_only_its_athlete_in_their_time_zone()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Ada"));
        await Subscribe(other, Phone + "-other");
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        await browser.Post("/profile/time-zone", await browser.AntiforgeryToken("/profile"), ("Zone", "America/New_York"));
        // 12:00 in New York is 18:00 in Paris.
        var start = PlanTime;
        await PlanSession(browser, start);

        await RemindAt(start.AddMinutes(-30));
        Assert.Empty(_push.Requests);
        await RemindAt(start.AddHours(6).AddMinutes(-30));

        Assert.Equal(Phone, Assert.Single(_push.Requests).Uri);
    }

    [Theory]
    [InlineData("Before")]
    [InlineData("After")]
    public void Each_reminder_has_a_dozen_different_lines(string reminder)
    {
        var lines = Bodies(reminder);

        Assert.Equal(12, lines.Distinct(StringComparer.Ordinal).Count());
        // A missing resource would show its key.
        Assert.DoesNotContain(lines, line => line.StartsWith("Reminder.", StringComparison.Ordinal));
    }

    private List<string> Bodies(string reminder)
    {
        var text = _app.Services.GetRequiredService<IStringLocalizer<Resources.Sessions>>();
        return [.. Enumerable.Range(1, SessionReminders.Lines).Select(i => text[$"Reminder.{reminder}.Body.{i}"].Value)];
    }

    // #646, ADR 0049: a WOD planned is reminded as any plan.
    [Fact]
    public async Task A_planned_wod_is_reminded_as_any_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var start = PlanTime;
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", start.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "14"), ("Parts[0].Description", "Cindy"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        await RemindAt(start.AddMinutes(-59));

        Assert.Equal("Séance prévue à 12:00", Sent().Single().GetProperty("title").GetString());
    }

    private static (string, string)[] PlanFields(DateTime at) =>
        [("Date", at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo")];

    /// <summary>Plans a session and returns the address of its page.</summary>
    private static async Task<string> PlanSession(HttpClient browser, DateTime at)
    {
        var saved = await browser.Post("/sessions/plan?skill=knee-push-up", await browser.AntiforgeryToken("/sessions/new"), PlanFields(at));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    private static DateTimeOffset Instant(DateTime paris) => new DateTimeOffset(paris, Paris.GetUtcOffset(paris)).ToUniversalTime();

    /// <summary>One pass of the background task at a time of Paris.</summary>
    private async Task RemindAt(DateTime paris)
    {
        _app.Time.SetUtcNow(Instant(paris));
        await _app.Services.GetRequiredService<SessionReminders>().SendDue(TestContext.Current.CancellationToken);
    }

    private List<JsonElement> Sent() => [.. _push.Requests.Select(r => JsonElement.Parse(Decrypt(r.Body)))];
}
