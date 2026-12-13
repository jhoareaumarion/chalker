using System.Net;
using System.Text.Json;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #180: a bug described in Chalker becomes an issue in the private feedback repository.
public sealed class BugReportTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task A_report_becomes_a_bug_issue_signed_and_dated()
    {
        var app = WithGitHub();
        var user = StubUser.Member() with { GivenName = "Enzo", FamilyName = "Muzart", Email = "enzo@example.test" };
        var browser = await app.SignedInBrowser(user);

        var sent = await browser.Post("/bug-report", await browser.AntiforgeryToken("/bug-report"),
            ("Title", "Le score disparaît"), ("Description", "J'enregistre,\r\npuis plus rien."), ("From", "/sessions/new"), ("Device", "screen 390x844\r\n~~~"));

        Assert.Equal("/bug-report?sent=True", sent.Headers.Location!.OriginalString);
        var (uri, authorization, json) = Assert.Single(_github.Requests);
        Assert.Equal("https://api.github.com/repos/jhoareaumarion/chalker-feedbacks/issues", uri);
        Assert.Equal("Bearer test-token", authorization);
        var issue = JsonElement.Parse(json);
        Assert.Equal("Le score disparaît", issue.GetProperty("title").GetString());
        Assert.Equal("bug", issue.GetProperty("labels")[0].GetString());
        var body = issue.GetProperty("body").GetString()!;
        Assert.Contains("`Enzo MUZART <enzo@example.test>`", body, StringComparison.Ordinal);
        Assert.Contains("J'enregistre,\npuis plus rien.", body, StringComparison.Ordinal);
        Assert.Contains($"Sent at (UTC): {_app.Time.GetUtcNow().UtcDateTime:yyyy-MM-dd'T'HH:mm:ss.fff'Z'}", body, StringComparison.Ordinal);
        Assert.Contains("Previous page: /sessions/new", body, StringComparison.Ordinal);
        Assert.Contains("Device: screen 390x844 ~~~", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task When_GitHub_refuses_the_text_is_kept()
    {
        _github.Answer = HttpStatusCode.Unauthorized;
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        var page = await (await browser.Post("/bug-report", await browser.AntiforgeryToken("/bug-report"), ("Title", "Titre"), ("Description", "Mon texte"))).ReadHtml();

        Assert.StartsWith("Le signalement n'a pas pu être envoyé.", page.QuerySelector("[role=alert]")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("Mon texte", page.QuerySelector("#description")!.TextContent);
    }

    [Fact]
    public async Task An_empty_report_is_refused_and_nothing_is_sent()
    {
        var browser = await WithGitHub().SignedInBrowser(StubUser.Member());

        var page = await (await browser.Post("/bug-report", await browser.AntiforgeryToken("/bug-report"), ("Title", " "), ("Description", ""))).ReadHtml();

        Assert.Equal(2, page.QuerySelectorAll("[role=alert]").Length);
        Assert.Empty(_github.Requests);
    }

    [Fact]
    public async Task The_profile_links_to_the_report_page_only_when_a_token_is_set()
    {
        var with = await WithGitHub().SignedInBrowser(StubUser.Member());
        Assert.NotNull((await (await with.Get("/profile")).ReadHtml()).QuerySelector("#report-bug"));

        await using var bare = new ChalkerFactory(postgres);
        await bare.InitializeAsync();
        var without = await bare.SignedInBrowser(StubUser.Member());
        Assert.Null((await (await without.Get("/profile")).ReadHtml()).QuerySelector("#report-bug"));
        Assert.Equal(HttpStatusCode.NotFound, (await without.Get("/bug-report")).StatusCode);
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

        public List<(string Uri, string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(Answer);
        }
    }
}
