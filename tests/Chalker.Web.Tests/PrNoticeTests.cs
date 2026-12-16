using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Tests;

// #567, ADR 0045: the evening of a new automatic PR, one notification names the day's PRs.
public sealed partial class NotificationTests
{
    private DateTime? _day;

    /// <summary>Tomorrow, fixed for the test: the clock only goes forward, whatever the time the tests run at.</summary>
    private DateTime Day => _day ??= TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).Date.AddDays(1);

    [Fact]
    public async Task A_new_automatic_PR_is_notified_once_at_19_00_with_the_day_s_PRs_and_opens_the_PR_board()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var day = Day;
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await DoneForce(browser, day.AddHours(10), (squat, "107.5", "1"), (deadlift, "122.5", "3"));

        await RemindAt(day.AddHours(18).AddMinutes(59));
        Assert.Empty(_push.Requests);

        await RemindAt(day.AddHours(19));
        await RemindAt(day.AddHours(19).AddMinutes(1));
        await RemindAt(day.AddHours(23).AddMinutes(59));

        var notice = Assert.Single(Sent());
        Assert.Equal("Nouveau PR !", notice.GetProperty("title").GetString());
        var body = notice.GetProperty("body").GetString()!;
        Assert.StartsWith("Back squat 107,5 kg en 1RM, Deadlift 122,5 kg en 3RM. ", body, StringComparison.Ordinal);
        Assert.Contains(body["Back squat 107,5 kg en 1RM, Deadlift 122,5 kg en 3RM. ".Length..], PrLines());
        Assert.Equal("/prs", notice.GetProperty("url").GetString());
    }

    [Fact]
    public async Task A_PR_recorded_later_that_evening_goes_at_the_next_tick_and_a_missed_day_is_not_sent_the_next_day()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var day = Day;
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await DoneForce(browser, day.AddHours(10), (squat, "100", "1"));
        await RemindAt(day.AddHours(19));
        Assert.Single(_push.Requests);

        await DoneForce(browser, day.AddHours(20), (deadlift, "120", "3"));
        await RemindAt(day.AddHours(20).AddMinutes(1));
        Assert.Equal(2, _push.Requests.Count);
        Assert.StartsWith("Deadlift 120 kg en 3RM. ", Sent().Last().GetProperty("body").GetString(), StringComparison.Ordinal);

        // Recorded at 23:30, no tick before midnight.
        await DoneForce(browser, day.AddHours(23).AddMinutes(30), (squat, "105", "1"));
        await RemindAt(day.AddDays(1).AddHours(19));
        Assert.Equal(2, _push.Requests.Count);
    }

    [Fact]
    public async Task A_record_typed_by_hand_is_not_notified()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var squat = await LiftId("back squat");
        _app.Time.SetUtcNow(Instant(Day.AddHours(10)));
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"),
            ("Lift", squat.ToString()), ("Reps", "1"), ("Load", "100"), ("Date", Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        await RemindAt(Day.AddHours(19));

        Assert.Empty(_push.Requests);
    }

    [Fact]
    public async Task Nothing_is_sent_without_a_subscription_and_the_PR_stays_for_a_device_added_that_evening()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var day = Day;
        await DoneForce(browser, day.AddHours(10), (await LiftId("back squat"), "100", "1"));

        await RemindAt(day.AddHours(19));
        Assert.Empty(_push.Requests);

        await Subscribe(browser, Phone);
        await RemindAt(day.AddHours(20));
        Assert.Single(_push.Requests);
    }

    [Fact]
    public async Task Two_passes_at_once_send_it_once()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Subscribe(browser, Phone);
        var day = Day;
        await DoneForce(browser, day.AddHours(10), (await LiftId("back squat"), "100", "1"));
        _app.Time.SetUtcNow(Instant(day.AddHours(19)));
        var reminders = _app.Services.GetRequiredService<SessionReminders>();

        await Task.WhenAll(reminders.SendDue(TestContext.Current.CancellationToken), reminders.SendDue(TestContext.Current.CancellationToken));

        Assert.Single(_push.Requests);
    }

    [Fact]
    public void The_PR_notice_has_a_dozen_different_sentences()
    {
        var lines = PrLines();

        Assert.Equal(12, lines.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(lines, line => line.StartsWith("PR.Notice.", StringComparison.Ordinal));
    }

    private List<string> PrLines()
    {
        var text = _app.Services.GetRequiredService<IStringLocalizer<Resources.Sessions>>();
        return [.. Enumerable.Range(1, SessionReminders.Lines).Select(i => text[$"PR.Notice.Body.{i}"].Value)];
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Saves a done session at a time of Paris, with one Force part per lift (a single set of the reps and load).</summary>
    private async Task DoneForce(HttpClient browser, DateTime paris, params (Guid Lift, string Load, string Reps)[] lifts)
    {
        _app.Time.SetUtcNow(Instant(paris.AddMinutes(1)));
        var fields = new List<(string, string)> { ("Date", paris.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)) };
        for (var i = 0; i < lifts.Length; i++)
        {
            fields.AddRange([($"Parts[{i}].Type", "strength"), ($"Parts[{i}].ForceCapMin", "20"), ($"Parts[{i}].Lift", lifts[i].Lift.ToString()),
                ($"Parts[{i}].Sets[0].Reps", lifts[i].Reps), ($"Parts[{i}].Sets[0].Load", lifts[i].Load)]);
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
    }
}
