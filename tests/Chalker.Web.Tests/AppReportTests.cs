using System.Net;
using System.Text;
using System.Text.Json;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1134: a bug described in the app becomes an issue of the private feedback repository, as one of the site does.
public sealed class AppReportTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Audience = "chalker-api";
    private const string Reports = "/api/v1/reports";

    private readonly GitHubStub _github = new();
    private readonly ChalkerFactory _app = new(postgres)
    {
        Settings = { ["Chalker:Api:Audience"] = Audience, ["Chalker:BugReport:Token"] = "test-token" },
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

    [Fact]
    public async Task A_report_of_the_app_becomes_a_bug_issue_that_says_which_app_sent_it()
    {
        await _app.SignedInBrowser(StubUser.Member("a", "Enzo Muzart"));
        var id = Guid.NewGuid();

        var sent = await Send("a", Report(id, "Le score\ndisparaît", "J'enregistre,\r\npuis plus rien.", "Application : 0.1.23\n~~~\n@someone"));

        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
        var (uri, authorization, json) = Assert.Single(_github.Requests);
        Assert.Equal("https://api.github.com/repos/jhoareaumarion/chalker-feedbacks/issues", uri);
        Assert.Equal("Bearer test-token", authorization);
        var issue = JsonElement.Parse(json);
        Assert.Equal("Le score disparaît", issue.GetProperty("title").GetString());
        Assert.Equal("bug", Assert.Single(issue.GetProperty("labels").EnumerateArray()).GetString());
        var body = issue.GetProperty("body").GetString()!;
        Assert.StartsWith("**Reported by:** `Enzo Muzart`\n\n## Description\n\nJ'enregistre,\npuis plus rien.\n\n## Metadata", body, StringComparison.Ordinal);
        Assert.Contains("Sent from: Android app", body, StringComparison.Ordinal);
        Assert.Contains($"Sent at (UTC): {_app.Time.GetUtcNow().UtcDateTime:yyyy-MM-dd'T'HH:mm:ss.fff'Z'}", body, StringComparison.Ordinal);
        Assert.Contains("App version: 0.1.23\nAndroid version: 15\nPhone model: Google Pixel 7 '''", body, StringComparison.Ordinal);
        Assert.Contains($"Athlete id: {await AthleteId("a")}\nReport id: {id}", body, StringComparison.Ordinal);
        Assert.Contains("Trace id: ", body, StringComparison.Ordinal);
        // The diagnosis cannot close its block.
        Assert.EndsWith("## Diagnosis\n\n~~~~text\nApplication : 0.1.23\n~~~\n@someone\n~~~~", body, StringComparison.Ordinal);
        Assert.DoesNotContain('@', body[..body.IndexOf("## Diagnosis", StringComparison.Ordinal)]);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("disparaît", StringComparison.Ordinal) || l.Contains("plus rien", StringComparison.Ordinal)
            || l.Contains("@someone", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_report_sent_again_makes_no_second_issue_and_another_one_does()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var report = Report(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NoContent, (await Send("a", report)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send("a", report)).StatusCode);
        Assert.Single(_github.Requests);

        Assert.Equal(HttpStatusCode.NoContent, (await Send("a", Report(Guid.NewGuid()))).StatusCode);
        Assert.Equal(2, _github.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task When_GitHub_does_not_take_it_the_app_is_told_and_the_same_report_can_be_sent_again(HttpStatusCode answer)
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        var report = Report(Guid.NewGuid());
        _github.Answer = answer;

        await AssertError(await Send("a", report), HttpStatusCode.FailedDependency, "github_unavailable");
        _github.Answer = HttpStatusCode.Created;

        Assert.Equal(HttpStatusCode.NoContent, (await Send("a", report)).StatusCode);
        Assert.Equal(2, _github.Requests.Count);
    }

    [Fact]
    public async Task An_athlete_sends_five_reports_an_hour()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        await _app.SignedInBrowser(StubUser.Member("b"));
        for (var one = 0; one < 5; one++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Send("a", Report(Guid.NewGuid()))).StatusCode);
        }

        var sixth = Report(Guid.NewGuid());
        await AssertError(await Send("a", sixth), HttpStatusCode.TooManyRequests, "too_many_reports");
        Assert.Equal(HttpStatusCode.NoContent, (await Send("b", Report(Guid.NewGuid()))).StatusCode);

        _app.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.NoContent, (await Send("a", sixth)).StatusCode);
        Assert.Equal(7, _github.Requests.Count);
    }

    [Fact]
    public async Task A_member_without_a_logbook_reports_under_their_account_and_nobody_else_does()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await Send("new", Report(Guid.NewGuid()))).StatusCode);
        var body = JsonElement.Parse(Assert.Single(_github.Requests).Body).GetProperty("body").GetString()!;
        Assert.StartsWith("**Reported by:** `A member without a logbook on the site`", body, StringComparison.Ordinal);
        Assert.Contains("Athlete id: none (account new)", body, StringComparison.Ordinal);

        await AssertError(await Send(new StubUser("stranger"), Report(Guid.NewGuid())), HttpStatusCode.Forbidden, "not_a_member");
        await AssertError(await Post(_app.CreateBrowser(), Report(Guid.NewGuid())), HttpStatusCode.Unauthorized, "invalid_token");
        await AssertError(await (await _app.SignedInBrowser(StubUser.Member("a"))).PostAsync(new Uri(Reports, UriKind.Relative),
            Report(Guid.NewGuid()), TestContext.Current.CancellationToken), HttpStatusCode.Unauthorized, "invalid_token");
        Assert.Single(_github.Requests);
    }

    [Theory]
    [InlineData("", "Texte", "")]
    [InlineData("Titre", " ", "")]
    [InlineData("101", "Texte", "")]
    [InlineData("Titre", "4001", "")]
    [InlineData("Titre", "Texte", "8001")]
    public async Task A_report_that_the_site_would_refuse_is_refused(string title, string description, string diagnosis)
    {
        static string Long(string value) => int.TryParse(value, out var length) ? new string('x', length) : value;

        await AssertError(await Send("new", Report(Guid.NewGuid(), Long(title), Long(description), Long(diagnosis))), HttpStatusCode.BadRequest, "bad_request");
        Assert.Empty(_github.Requests);
    }

    [Fact]
    public async Task A_body_that_is_not_a_report_is_refused()
    {
        await AssertError(await Send("new", Text("{")), HttpStatusCode.BadRequest, "bad_request");
        await AssertError(await Send("new", Text("{\"title\":\"a\",\"description\":\"b\"}")), HttpStatusCode.BadRequest, "bad_request");
        await AssertError(await Send("new", Text(new string(' ', 70_000))), HttpStatusCode.RequestEntityTooLarge, "too_large");
    }

    [Fact]
    public async Task Without_a_token_of_GitHub_the_address_does_not_exist()
    {
        await using var bare = new ChalkerFactory(postgres) { Settings = { ["Chalker:Api:Audience"] = Audience } };
        await bare.InitializeAsync();
        await bare.SignedInBrowser(StubUser.Member("a"));
        var phone = bare.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", bare.Idp.AccessToken(StubUser.Member("a"), Audience));

        await AssertError(await Post(phone, Report(Guid.NewGuid())), HttpStatusCode.NotFound, "not_found");
    }

    private static StringContent Text(string body) => new(body, Encoding.UTF8, "application/json");

    private static StringContent Report(Guid id, string title = "Titre", string description = "Texte", string diagnosis = "") =>
        Text(JsonSerializer.Serialize(
            new { id, title, description, diagnosis, appVersion = "0.1.23", androidVersion = "15", phoneModel = "Google\nPixel 7\n```" }));

    private Task<HttpResponseMessage> Send(string subject, HttpContent report) => Send(StubUser.Member(subject), report);

    private Task<HttpResponseMessage> Send(StubUser user, HttpContent report)
    {
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(user, Audience));
        return Post(phone, report);
    }

    private static Task<HttpResponseMessage> Post(HttpClient phone, HttpContent report) =>
        phone.PostAsync(new Uri(Reports, UriKind.Relative), report, TestContext.Current.CancellationToken);

    private async Task<Guid> AthleteId(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return (await db.Athletes.SingleAsync(a => a.Subject == subject, TestContext.Current.CancellationToken)).Id;
    }

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(error, JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).GetProperty("error").GetString());
    }

    private sealed class GitHubStub : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.Created;

        public List<(string Uri, string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(Answer);
        }
    }
}
