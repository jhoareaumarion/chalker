using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1390: a movement added in the app becomes a "data-request" issue, as one added on the site does (DataRequestTests).
public sealed class AppMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly GitHubStub _github = new();
    private readonly ChalkerFactory _app = new(postgres)
    {
        Settings = { ["Chalker:Api:Audience"] = "chalker-api", ["Chalker:BugReport:Token"] = "test-token" },
    };

    public async ValueTask InitializeAsync()
    {
        _app.GitHub = _github;
        await _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _github.Dispose();
    }

    [Theory]
    [InlineData(true, "Lift: yes")]
    [InlineData(false, "Lift: no")]
    public async Task A_movement_of_the_app_makes_the_issue_of_the_site_and_names_nobody(bool lift, string said)
    {
        await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var before = await Movements();

        var sent = await Send("author", Guid.NewGuid(), "@octocat ~~~ Sandbag\ncarry", lift);

        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
        var issue = JsonElement.Parse(Assert.Single(_github.Bodies));
        Assert.Equal("data-request", Assert.Single(issue.GetProperty("labels").EnumerateArray()).GetString());
        Assert.Equal("Add movement: @octocat ~~~ Sandbag carry", issue.GetProperty("title").GetString());
        var body = issue.GetProperty("body").GetString()!;
        Assert.Contains("~~~~text\n@octocat ~~~ Sandbag carry\n~~~~\n", body, StringComparison.Ordinal);
        Assert.Contains(said, body, StringComparison.Ordinal);
        Assert.Contains($"Added on (UTC): {_app.Time.GetUtcNow().UtcDateTime:yyyy-MM-dd}", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Alice", body, StringComparison.Ordinal);
        Assert.DoesNotContain("author", body, StringComparison.Ordinal);
        Assert.Equal(before, await Movements());
    }

    [Fact]
    public async Task The_same_movement_sent_again_makes_no_second_issue_unless_GitHub_did_not_take_it()
    {
        var id = Guid.NewGuid();
        _github.Answer = HttpStatusCode.InternalServerError;
        await AppApiTests.AssertError(await Send("new", id), HttpStatusCode.FailedDependency, "github_unavailable");

        _github.Answer = HttpStatusCode.Created;
        Assert.Equal(HttpStatusCode.NoContent, (await Send("new", id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send("new", id)).StatusCode);
        Assert.Equal(2, _github.Bodies.Count);
    }

    [Fact]
    public async Task Twenty_an_hour_and_the_reports_of_a_bug_have_their_own_share()
    {
        for (var one = 0; one < 20; one++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Send("new", Guid.NewGuid())).StatusCode);
        }

        await AppApiTests.AssertError(await Send("new", Guid.NewGuid()), HttpStatusCode.TooManyRequests, "too_many_reports");
        var report = await Phone("new").PostAsJsonAsync(new Uri("/api/v1/reports", UriKind.Relative),
            new { id = Guid.NewGuid(), title = "Titre", description = "Texte" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, report.StatusCode);
    }

    [Fact]
    public async Task What_is_not_a_movement_is_refused_and_so_is_who_is_not_a_member()
    {
        await AppApiTests.AssertError(await Send("new", Guid.Empty), HttpStatusCode.BadRequest, "bad_request");
        await AppApiTests.AssertError(await Send("new", Guid.NewGuid(), " a "), HttpStatusCode.BadRequest, "bad_request");
        await AppApiTests.AssertError(await Send("new", Guid.NewGuid(), new string('x', 61)), HttpStatusCode.BadRequest, "bad_request");
        await AppApiTests.AssertError(await Post(_app.CreateBrowser(), Guid.NewGuid(), "Sandbag carry", false), HttpStatusCode.Unauthorized, "invalid_token");
        Assert.Empty(_github.Bodies);
    }

    private HttpClient Phone(string subject)
    {
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(subject), "chalker-api"));
        return phone;
    }

    private Task<HttpResponseMessage> Send(string subject, Guid id, string name = "Sandbag carry", bool lift = false) => Post(Phone(subject), id, name, lift);

    private static Task<HttpResponseMessage> Post(HttpClient phone, Guid id, string name, bool lift) =>
        phone.PostAsJsonAsync(new Uri("/api/v1/movements", UriKind.Relative), new { id, name, lift }, TestContext.Current.CancellationToken);

    private async Task<int> Movements()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.CountAsync(TestContext.Current.CancellationToken);
    }

    private sealed class GitHubStub : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.Created;

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(Answer);
        }
    }
}
