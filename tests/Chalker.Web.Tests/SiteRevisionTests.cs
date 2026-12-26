using System.Globalization;
using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1139: the site knows that the athlete changed something after a copy, and tells the app where the logbook is.
public class SiteRevisionTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Export = "/api/v1/export";

    private readonly ChalkerFactory _app = new(postgres) { Settings = { ["Chalker:Api:Audience"] = "chalker-api" } };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Every_change_of_the_athlete_counts_and_only_for_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        await _app.SignedInBrowser(StubUser.Member("b"));
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Lift();

        await Counts(() => Record(browser, token, lift));
        var record = await Db(db => db.RepMaxRecords.IgnoreQueryFilters().Select(r => r.Id).SingleAsync(Cancel));
        await Counts(() => browser.Post($"/prs/{record}/edit", token, ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "105"), ("Date", "2026-01-05")));
        await Counts(() => browser.Post($"/prs/{record}/delete", token));
        await Counts(() => browser.Post("/lifts", token, ("NewName", "Sandbag of a")));
        await Counts(() => browser.Post("/profile/height", token, ("Height", "180")));
        await Counts(() => browser.Post("/profile/target", token, ("Target", "3")));
        await Counts(() => browser.Post("/profile/weight/new", token, ("Weight", "80"), ("Date", "2026-01-05")));
        await Counts(() => browser.Post("/skills/ring-row", token, ("Had", "0"), ("Position", "1"), ("Date", "2026-01-05")));

        Assert.Equal(0, await Revision("b"));

        async Task Counts(Func<Task<HttpResponseMessage>> change)
        {
            var before = await Revision();
            var response = await change();
            Assert.True(await Revision() > before, $"{response.RequestMessage!.RequestUri} answered {(int)response.StatusCode} and did not count.");
        }
    }

    [Fact]
    public async Task What_the_site_receives_a_message_closed_a_refusal_and_a_page_read_do_not_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var token = await browser.AntiforgeryToken("/profile");
        await Record(browser, token, await Lift());
        var before = await Revision();
        var id = await Db(db => db.Athletes.Select(a => a.Id).SingleAsync(Cancel));

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await using var received = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(id));
            received.WearableRecords.Add(WearableRecord.Receive(WearableRecord.Polar, WearableRecord.Night, "one", _app.Time.GetUtcNow(), "{}", _app.Time.GetUtcNow()));
            await received.SaveChangesAsync(Cancel);
        }

        await browser.Post("/?handler=Seen", token);
        await browser.Post("/prs/new", token, ("Lift", (await Lift()).ToString()), ("Reps", "1"), ("Load", "900"), ("Date", "2026-01-05"));
        await browser.Post("/profile/notifications?handler=Unsubscribe", token, ("endpoint", "https://push.example/none"));
        foreach (var page in new[] { "/", "/sessions", "/prs", "/skills", "/profile", "/muscles", "/sessions/new", "/offline/pages", "/outbox/session" })
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.Get(page)).StatusCode);
        }

        await _app.SignedInBrowser(StubUser.Member("a"));

        Assert.Equal(before, await Revision());
    }

    [Fact]
    public async Task Changes_made_at_once_all_count_and_one_that_fails_does_not()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Lift();

        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Record(browser, token, lift)));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.Redirect, a.StatusCode));
        Assert.Equal(12, await Db(db => db.RepMaxRecords.IgnoreQueryFilters().CountAsync(Cancel)));
        Assert.Equal(12, await Revision());

        // The database refuses the row: the count goes back with it.
        await Db(db => db.Database.ExecuteSqlRawAsync("alter table rep_max_records add constraint no_more check (load_kg <> 100) not valid", Cancel));
        Assert.Equal(HttpStatusCode.InternalServerError, (await Record(browser, token, lift)).StatusCode);
        Assert.Equal(12, await Revision());
    }

    [Fact]
    public async Task The_app_is_told_where_the_logbook_is()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        // The day is the athlete's: already the 13th in Auckland.
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 12, 18, 21, 0, TimeSpan.Zero));
        await Set("time_zone = 'Pacific/Auckland', polar_connected_at = now()");

        var open = await Site();
        Assert.Equal("open", open.GetProperty("state").GetString());
        Assert.Equal("2027-02-12", open.GetProperty("deletionFrom").GetString());
        Assert.Equal("polar", Assert.Single(open.GetProperty("connectedApps").EnumerateArray()).GetString());
        Assert.All(["switchedAt", "switchedWith", "deletedAt", "undone"], p => Assert.Equal(JsonValueKind.Null, open.GetProperty(p).ValueKind));

        var backup = Guid.NewGuid();
        await Set($"switched_at = '2027-01-12T18:21:00Z', switch_backup_id = '{backup}', deletion_from = '2027-02-11'");
        _app.Time.Advance(TimeSpan.FromDays(5));
        var switched = await Site();
        Assert.Equal("switched", switched.GetProperty("state").GetString());
        Assert.Equal(new DateTimeOffset(2027, 1, 12, 18, 21, 0, TimeSpan.Zero), switched.GetProperty("switchedAt").GetDateTimeOffset());
        Assert.Equal(backup, switched.GetProperty("switchedWith").GetGuid());
        Assert.Equal("2027-02-11", switched.GetProperty("deletionFrom").GetString());

        await Set("site_deleted_at = '2027-02-13T09:00:00Z'");
        var deleted = await Site();
        Assert.Equal("deleted", deleted.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, deleted.GetProperty("deletionFrom").ValueKind);
        Assert.Equal(new DateTimeOffset(2027, 2, 13, 9, 0, 0, TimeSpan.Zero), deleted.GetProperty("deletedAt").GetDateTimeOffset());

        await Set("site_deleted_at = null, deletion_from = null, switch_backup_id = null");
        var never = await Site();
        Assert.Equal("none", never.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, never.GetProperty("switchedAt").ValueKind);

        await Set("switched_at = null, switch_undone_at = '2027-01-18T18:00:00Z', undone_switched_at = '2027-01-12T18:21:00Z'");
        var undone = await Site();
        Assert.Equal("open", undone.GetProperty("state").GetString());
        Assert.Equal(new DateTimeOffset(2027, 1, 18, 18, 0, 0, TimeSpan.Zero), undone.GetProperty("undone").GetProperty("at").GetDateTimeOffset());
        Assert.Equal(new DateTimeOffset(2027, 1, 12, 18, 21, 0, TimeSpan.Zero), undone.GetProperty("undone").GetProperty("switchedAt").GetDateTimeOffset());

        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains(backup.ToString(), StringComparison.Ordinal) || l.Contains("connectedApps", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_copy_names_the_athlete_their_last_change_and_its_time_and_only_the_server_reads_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        await Record(browser, await browser.AntiforgeryToken("/profile"), await Lift());

        var export = await Json(await Phone("a").Get(Export));
        var text = export.GetProperty("copy").GetString()!;

        var copies = _app.Services.GetRequiredService<SiteCopies>();
        var copy = copies.Open(text)!;
        Assert.Equal((await Db(db => db.Athletes.Select(a => a.Id).SingleAsync(Cancel)), 1L), (copy.Athlete, copy.Revision));
        Assert.Equal(export.GetProperty("exportedAt").GetDateTimeOffset(), copy.MadeAt, TimeSpan.FromMilliseconds(1));
        Assert.All(["", "x", text[..^3], text + "AAAA"], wrong => Assert.Null(copies.Open(wrong)));
    }

    [Theory]
    [InlineData("site_deleted_at = now(), deletion_from = '2027-02-11'")]
    [InlineData("deletion_from = null")]
    public async Task Without_a_logbook_on_the_site_there_is_nothing_to_copy(string state)
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        await Set("switched_at = now(), " + state);

        await AppApiTests.AssertError(await Phone("a").Get(Export), HttpStatusCode.Gone, "no_site_logbook");
    }

    [Fact]
    public async Task After_a_switch_the_logbook_can_still_be_copied_until_the_deletion()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));
        await Set("switched_at = now(), deletion_from = '2027-02-11'");

        Assert.Equal(HttpStatusCode.OK, (await Phone("a").Get(Export)).StatusCode);
    }

    private HttpClient Phone(string subject)
    {
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member(subject), "chalker-api"));
        return phone;
    }

    private async Task<JsonElement> Site()
    {
        var response = await Phone("a").Get("/api/v1/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("site");
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) => JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel));

    private static Task<HttpResponseMessage> Record(HttpClient browser, string token, Guid lift) =>
        browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "100"), ("Date", "2026-01-05"));

    private Task<Guid> Lift() => Db(db => db.Movements.Where(m => m.IsLift).OrderBy(m => m.NameKey).Select(m => m.Id).FirstAsync(Cancel));

    private Task<long> Revision(string subject = "a") => Db(db => db.Athletes.Where(a => a.Subject == subject).Select(a => a.SiteRevision).SingleAsync(Cancel));

    private Task<int> Set(string columns) => Db(db => db.Database.ExecuteSqlRawAsync(string.Create(CultureInfo.InvariantCulture, $"update athletes set {columns} where subject = 'a'"), Cancel));

    private async Task<T> Db<T>(Func<ChalkerDbContext, Task<T>> work)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}
