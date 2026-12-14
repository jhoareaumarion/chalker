using System.Net;
using System.Text.RegularExpressions;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #200, ADR 0025: a change made from an older state of an entry overwrites nothing.
public class EntryVersionTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_second_of_two_edits_of_a_session_is_shown_both_and_applied_only_when_saved_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var edit = await NewSession(browser);
        var version = await Version(browser, edit);
        // The version is the time of the change, and the test's clock stands still.
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        await browser.Post(edit, await browser.AntiforgeryToken(edit), Session("Deuxième", version));

        var refused = await browser.Post(edit, await browser.AntiforgeryToken(edit), Session("Troisième", version));

        var page = await refused.ReadHtml();
        Assert.Contains("Deuxième", page.QuerySelector("[role=alert]")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Troisième", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Equal("Deuxième", await Description());

        var kept = await browser.Post(edit, await browser.AntiforgeryToken(edit), Session("Troisième", page.QuerySelector("input[name=Version]")!.GetAttribute("value")!));

        Assert.Equal(HttpStatusCode.Redirect, kept.StatusCode);
        Assert.Equal("Troisième", await Description());
    }

    [Fact]
    public async Task A_replayed_change_made_from_an_older_state_is_refused_with_what_would_apply_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var edit = await NewSession(browser);
        var delete = edit.Replace("/edit", "/delete", StringComparison.Ordinal);
        var version = await Version(browser, delete);
        // The version is the time of the change, and the test's clock stands still.
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        await browser.Post(edit, await browser.AntiforgeryToken(edit), Session("Deuxième", version));

        var refused = await Replay(browser, delete, ("Version", version));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var said = await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var mine = Regex.Match(said, "data-field=\"Version\" data-value=\"(\\d+)\"").Groups[1].Value;
        Assert.Equal("Deuxième", await Description());

        Assert.Equal(HttpStatusCode.NoContent, (await Replay(browser, delete, ("Version", mine))).StatusCode);
        // Deleted already: nothing more to do, and no error.
        Assert.Equal(HttpStatusCode.NoContent, (await Replay(browser, delete, ("Version", mine))).StatusCode);
        // An edit of it is not applied.
        Assert.Equal(HttpStatusCode.NotFound, (await Replay(browser, edit, Session("Quatrième", mine))).StatusCode);
    }

    [Fact]
    public async Task A_record_changed_since_is_neither_corrected_nor_deleted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await Query(db => db.Movements.Where(m => m.NameKey == "bench press").Select(m => m.Id).SingleAsync());
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", bench.ToString()), ("Reps", "1"), ("Load", "100"), ("Date", "2026-01-05"));
        var id = await Query(db => db.RepMaxRecords.IgnoreQueryFilters().Select(r => r.Id).SingleAsync());
        var (edit, delete) = ($"/prs/{id}/edit", $"/prs/{id}/delete");
        var version = await Version(browser, delete);
        // The version is the time of the change, and the test's clock stands still.
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        await browser.Post(edit, await browser.AntiforgeryToken(edit), ("Version", version), ("Reps", "1"), ("Load", "105"), ("Date", "2026-01-05"));

        var corrected = await Replay(browser, edit, ("Version", version), ("Reps", "1"), ("Load", "90"), ("Date", "2026-01-05"));
        var deleted = await browser.Post(delete, await browser.AntiforgeryToken(delete), ("Version", version));

        Assert.Equal(HttpStatusCode.Conflict, corrected.StatusCode);
        Assert.Contains("105", await corrected.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("105", (await deleted.ReadHtml()).QuerySelector("[role=alert]")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(105, await Query(db => db.RepMaxRecords.IgnoreQueryFilters().Select(r => r.LoadKg).SingleAsync()));
    }

    private static (string, string)[] Session(string description, string version) =>
        [("Version", version), ("Date", "2026-01-05T10:00"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", description)];

    private async Task<string> NewSession(HttpClient browser)
    {
        await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-01-05T10:00"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Première"));
        var id = await Query(db => db.Sessions.IgnoreQueryFilters().Select(s => s.Id).SingleAsync());
        return $"/sessions/{id}/edit";
    }

    private static async Task<string> Version(HttpClient browser, string page) =>
        (await (await browser.Get(page)).ReadHtml()).QuerySelector("input[name=Version]")!.GetAttribute("value")!;

    private static async Task<HttpResponseMessage> Replay(HttpClient browser, string path, params (string Name, string Value)[] fields)
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", token), new("Operation", Guid.NewGuid().ToString()),
                .. fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)),
            ]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private Task<string?> Description() =>
        Query(async db => (await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).SingleAsync()).Parts.OfType<Chalker.Domain.FreeFormPart>().Single().Description);

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}
