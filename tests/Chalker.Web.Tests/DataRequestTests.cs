using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #418: a movement an athlete adds becomes a "data-request" issue, so the operator gives it its data.
public sealed class DataRequestTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly GitHubStub _github = new();
    private readonly ChalkerFactory _app = new(postgres);

    public async ValueTask InitializeAsync() => await _app.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _github.Dispose();
    }

    [Fact]
    public async Task A_lift_added_in_the_catalogue_makes_one_labelled_issue_without_the_athlete()
    {
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member("author", "Alice Author"));

        await browser.Post("/lifts", await browser.AntiforgeryToken("/lifts"), ("NewName", "@octocat ~~~ Zercher squat"));

        var (uri, _, json) = Assert.Single(_github.Requests);
        Assert.Equal("https://api.github.com/repos/jhoareaumarion/chalker-feedbacks/issues", uri);
        var issue = JsonElement.Parse(json);
        Assert.Equal("data-request", Assert.Single(issue.GetProperty("labels").EnumerateArray()).GetString());
        Assert.Equal("Add movement: @octocat ~~~ Zercher squat", issue.GetProperty("title").GetString());
        var body = issue.GetProperty("body").GetString()!;
        Assert.Contains("~~~~text\n@octocat ~~~ Zercher squat\n~~~~\n", body, StringComparison.Ordinal);
        Assert.Contains("Lift: yes", body, StringComparison.Ordinal);
        Assert.Contains($"Added on (UTC): {_app.Time.GetUtcNow().UtcDateTime:yyyy-MM-dd}", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Alice", body, StringComparison.Ordinal);
        Assert.DoesNotContain("author", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_movement_added_in_a_session_form_makes_an_issue_that_says_it_is_not_a_lift()
    {
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1"));

        var (_, _, json) = Assert.Single(_github.Requests);
        var issue = JsonElement.Parse(json);
        Assert.Equal("Add movement: Sandbag carry", issue.GetProperty("title").GetString());
        Assert.Contains("Lift: no", issue.GetProperty("body").GetString()!, StringComparison.Ordinal);
    }

    // #199: a session saved without a network names a movement that was not in the catalogue on the phone.
    [Fact]
    public async Task A_movement_added_by_a_session_saved_offline_makes_one_issue()
    {
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", "2026-12-01"), ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", "new:Sandbag carry"), ("Parts[0].Movements[1]", "new:sandbag Carry "));

        var (_, _, json) = Assert.Single(_github.Requests);
        Assert.Equal("Add movement: Sandbag carry", JsonElement.Parse(json).GetProperty("title").GetString());
    }

    [Fact]
    public async Task When_GitHub_refuses_the_movement_is_still_created_and_the_log_has_its_id_only()
    {
        _github.Answer = HttpStatusCode.Unauthorized;
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member("author", "Alice Author"));

        var added = await browser.Post("/lifts", await browser.AntiforgeryToken("/lifts"), ("NewName", "Zercher squat"));

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        Assert.StartsWith("/lifts/", added.Headers.Location!.OriginalString, StringComparison.Ordinal);
        var movement = await Zercher();
        var log = string.Join('\n', _app.Logs.Lines);
        Assert.Contains($"Data request not created for movement {movement.Id}", log, StringComparison.Ordinal);
        Assert.DoesNotContain("Alice", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task When_GitHub_cannot_be_reached_the_movement_is_still_created()
    {
        _github.Fail = true;
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        var added = await browser.Post("/lifts", await browser.AntiforgeryToken("/lifts"), ("NewName", "Zercher squat"));

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        Assert.Equal("Zercher squat", (await Zercher()).Name);
    }

    [Fact]
    public async Task Without_a_token_nothing_is_posted_and_the_movement_is_created()
    {
        _app.GitHub = _github;
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var added = await browser.Post("/lifts", await browser.AntiforgeryToken("/lifts"), ("NewName", "Zercher squat"));

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        Assert.Empty(_github.Requests);
        Assert.Equal("Zercher squat", (await Zercher()).Name);
    }

    [Fact]
    public async Task A_refused_duplicate_makes_no_issue()
    {
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        await browser.Post("/lifts", await browser.AntiforgeryToken("/lifts"), ("NewName", "Back squat"));

        Assert.Empty(_github.Requests);
    }

    private async Task<Movement> Zercher()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Movements.AsNoTracking().SingleAsync(m => m.NameKey == "zercher squat", TestContext.Current.CancellationToken);
    }

    private ChalkerFactory WithGitHub()
    {
        _app.Settings["Chalker:BugReport:Token"] = "test-token";
        _app.GitHub = _github;
        return _app;
    }

    private sealed class GitHubStub : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.Created;

        public bool Fail { get; set; }

        public List<(string Uri, string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return Fail ? throw new HttpRequestException("unreachable") : new HttpResponseMessage(Answer);
        }
    }
}
