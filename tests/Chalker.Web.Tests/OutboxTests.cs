using System.Globalization;
using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #195: the server's side of the outbox.
public class OutboxTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);
    private Guid _lift;

    public async ValueTask InitializeAsync()
    {
        await _app.InitializeAsync();
        await using var scope = _app.Services.CreateAsyncScope();
        _lift = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.Where(m => m.IsLift).Select(m => m.Id).FirstAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_same_operation_sent_twice_creates_one_record_and_is_a_success_both_times()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/prs/new");
        var operation = Guid.NewGuid();

        var first = await Send(browser, token, operation, "100");
        var second = await Send(browser, token, operation, "100");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.StartsWith($"/lifts/{_lift}?saved=", Assert.Single(first.Headers.GetValues("Chalker-Location")), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(1, await Records());
    }

    [Fact]
    public async Task The_same_operation_sent_twice_at_once_creates_one_record()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/prs/new");
        var operation = Guid.NewGuid();

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Send(browser, token, operation, "100")));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode));
        Assert.Equal(1, await Records());
    }

    [Fact]
    public async Task A_refused_operation_is_answered_422_with_the_form_and_can_be_sent_again_corrected()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/prs/new");
        var operation = Guid.NewGuid();

        var refused = await Send(browser, token, operation, "900");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.NotNull((await refused.ReadHtml()).QuerySelector(".error-msg"));

        Assert.Equal(HttpStatusCode.NoContent, (await Send(browser, token, operation, "100")).StatusCode);
        Assert.Equal(1, await Records());
    }

    [Fact]
    public async Task Two_athletes_may_use_the_same_identifier()
    {
        var first = await _app.SignedInBrowser(StubUser.Member("athlete-a"));
        var second = await _app.SignedInBrowser(StubUser.Member("athlete-b"));
        var operation = Guid.NewGuid();

        await Send(first, await first.AntiforgeryToken("/prs/new"), operation, "100");
        await Send(second, await second.AntiforgeryToken("/prs/new"), operation, "80");

        Assert.Equal(2, await Records());
    }

    [Fact]
    public async Task Without_a_session_the_outbox_is_told_401_and_without_a_token_403()
    {
        var anonymous = await Send(_app.CreateBrowser(), "none", Guid.NewGuid(), "100");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(browser, "forged", Guid.NewGuid(), "100")).StatusCode);
        Assert.Equal(0, await Records());
    }

    [Fact]
    public async Task The_session_names_the_athlete_and_gives_a_token_that_works()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/outbox/session");
        using var session = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(Assert.Single(response.Headers.GetValues("Chalker-Athlete")), session.RootElement.GetProperty("athlete").GetString());
        var sent = await Send(browser, session.RootElement.GetProperty("token").GetString()!, Guid.NewGuid(), "100");
        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
    }

    [Fact]
    public async Task A_skill_marked_since_from_another_device_is_not_overwritten_and_it_is_said()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/prs/new");
        Assert.Equal(HttpStatusCode.NoContent, (await Mark(browser, token, had: 0, position: 2)).StatusCode);

        var late = await Mark(browser, token, had: 0, position: 1);

        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Contains("Déjà noté depuis un autre appareil", (await late.ReadHtml()).QuerySelector(".error-msg")!.TextContent, StringComparison.Ordinal);
        await using var scope = _app.Services.CreateAsyncScope();
        var marked = Assert.Single(await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().SkillAchievements.IgnoreQueryFilters().ToListAsync(TestContext.Current.CancellationToken));
        var skill = _app.Services.GetRequiredService<SkillCatalogue>().Get("ring-row");
        Assert.Equal(skill.Levels[1], marked.Level);
    }

    private static async Task<HttpResponseMessage> Mark(HttpClient browser, string token, int had, int position)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/skills/ring-row", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", token), new("Operation", Guid.NewGuid().ToString()),
                new("Had", had.ToString(CultureInfo.InvariantCulture)), new("Position", position.ToString(CultureInfo.InvariantCulture)), new("Date", "2026-01-05"),
            ]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> Send(HttpClient browser, string token, Guid operation, string load)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/prs/new", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", token), new("Operation", operation.ToString()), new("Lift", _lift.ToString()),
                new("Reps", "1"), new("Load", load), new("Date", "2026-01-05"),
            ]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<int> Records()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken);
    }
}
