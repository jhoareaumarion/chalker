using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #1139: the app asks for the switch, or for the account of a new member, and nothing is lost whatever happens meanwhile.
public class AppSwitchTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Switch = "/api/v1/switch";
    private const string NewAthlete = "/api/v1/athlete";
    private const string Backups = "/api/v1/backups";

    private readonly string _volume = Directory.CreateTempSubdirectory("chalker-switch-").FullName;
    private readonly ChalkerFactory _app = new(postgres);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Auth:SessionLifetime"] = "400.00:00:00";
        _app.Settings["Chalker:Api:Audience"] = "chalker-api";
        _app.Settings["Chalker:Backups:Path"] = _volume;
        await _app.InitializeAsync();
        // Already the 13th in Paris.
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 12, 23, 21, 0, 123, TimeSpan.Zero).AddTicks(4567));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(_volume, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Directory.Delete(_volume, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("time_zone = time_zone")]
    // Neither the invitation nor the agreed date is a condition.
    [InlineData("app_invited_at = now()")]
    [InlineData("read_only_from = '2027-01-01'")]
    public async Task The_app_becomes_the_logbook_and_the_site_is_read_only(string before)
    {
        var (browser, phone) = await Athlete();
        await Set(before);
        var copy = await Copy(phone);
        var backup = await Backup(phone);

        var answer = await Ask(phone, copy, backup);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.True(answer.Headers.CacheControl!.NoStore);
        var site = (await Json(answer)).GetProperty("site");
        Assert.Equal("switched", site.GetProperty("state").GetString());
        Assert.Equal(backup, site.GetProperty("switchedWith").GetGuid());
        Assert.Equal("2027-02-12", site.GetProperty("deletionFrom").GetString());
        Assert.Equal(_app.Time.GetUtcNow(), site.GetProperty("switchedAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        Assert.Equal(site.GetRawText(), await Site(phone));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Record(browser)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/prs")).StatusCode);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains(backup.ToString(), StringComparison.Ordinal) || l.Contains(copy, StringComparison.Ordinal) || l.Contains("Enzo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_same_request_sent_again_gets_the_same_answer_even_without_the_backup()
    {
        var (_, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        var first = await (await Ask(phone, copy, backup)).Content.ReadAsStringAsync(Cancel);

        _app.Time.Advance(TimeSpan.FromDays(3));
        Assert.Equal(HttpStatusCode.NoContent, (await phone.DeleteAsync(new Uri($"{Backups}/{backup}", UriKind.Relative), Cancel)).StatusCode);
        var again = await Ask(phone, copy, backup);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(first, await again.Content.ReadAsStringAsync(Cancel));

        // Nor does it look at the volume.
        Directory.Delete(_volume, recursive: true);
        Assert.Equal(first, await (await Ask(phone, copy, backup)).Content.ReadAsStringAsync(Cancel));
        Directory.CreateDirectory(_volume);
    }

    [Theory]
    [InlineData("changed", "site_changed")]
    [InlineData("copy of another", "site_changed")]
    [InlineData("not a copy", "site_changed")]
    [InlineData("undone since", "site_changed")]
    [InlineData("unknown backup", "backup_needed")]
    [InlineData("backup before the copy", "backup_needed")]
    [InlineData("backup of another", "backup_needed")]
    [InlineData("changed, unknown backup", "site_changed")]
    [InlineData("switched with another backup", "already_switched")]
    [InlineData("deleted", "already_switched")]
    [InlineData("none", "already_switched")]
    public async Task A_switch_that_would_lose_something_is_refused_and_changes_nothing(string what, string error)
    {
        var (browser, phone) = await Athlete();
        var (_, other) = await Athlete("b");
        var early = await Backup(phone);
        // The next day: one backup of a day is kept, and this one must still be there.
        _app.Time.Advance(TimeSpan.FromDays(1));
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        var othersCopy = await Copy(other);
        var othersBackup = await Backup(other);
        const string switched = "switched_at = '2027-01-12T18:21:00Z', deletion_from = '2027-02-11', switch_backup_id = ";
        if (what.StartsWith("changed", StringComparison.Ordinal))
        {
            Assert.Equal(HttpStatusCode.Redirect, (await Record(browser)).StatusCode);
        }

        switch (what)
        {
            case "undone since":
                await Set($"{switched}'{backup}'");
                Assert.Equal(0, await Undo());
                break;
            case "switched with another backup":
                await Set($"{switched}'{early}'");
                break;
            case "deleted":
                await Set($"{switched}'{backup}', site_deleted_at = now()");
                break;
            case "none":
                await Set("switched_at = now()");
                break;
        }

        var before = await Row();
        Assert.Equal(HttpStatusCode.OK, (await phone.Get($"{Backups}/{early}")).StatusCode);
        await AppApiTests.AssertError(
            await Ask(
                phone,
                what switch { "copy of another" => othersCopy, "not a copy" => "made up", _ => copy },
                what switch
                {
                    "unknown backup" or "changed, unknown backup" => Guid.NewGuid(),
                    "backup before the copy" => early,
                    "backup of another" => othersBackup,
                    _ => backup,
                }),
            HttpStatusCode.Conflict,
            error);

        Assert.Equal(before, await Row());
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("{}", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("null", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("""{"copy":"x"}""", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("""{"copy":"","backup":"0197f1c5-0000-7000-8000-000000000001"}""", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("""{"copy":"x","backup":"no"}""", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("long", HttpStatusCode.RequestEntityTooLarge, "too_large")]
    public async Task A_request_that_is_not_one_is_refused(string body, HttpStatusCode status, string error)
    {
        var (_, phone) = await Athlete();

        await AppApiTests.AssertError(await Post(phone, Switch, body == "long" ? new string(' ', 8193) : body), status, error);

        Assert.Equal(LogbookPlace.Site, (await Row("a")).Logbook);
    }

    [Fact]
    public async Task Only_an_athlete_asks_and_for_themselves()
    {
        var (_, phone) = await Athlete();
        await Athlete("b");
        await AppApiTests.AssertError(await Post(_app.CreateBrowser(), Switch, "{}"), HttpStatusCode.Unauthorized, "invalid_token");
        await AppApiTests.AssertError(await Post(AppBackupsTests.Phone(_app, "new"), Switch, "{}"), HttpStatusCode.Forbidden, "unknown_athlete");

        Assert.Equal(HttpStatusCode.OK, (await Ask(phone, await Copy(phone), await Backup(phone))).StatusCode);

        Assert.Equal(LogbookPlace.Site, (await Row("b")).Logbook);
    }

    [Fact]
    public async Task With_the_volume_out_of_reach_nothing_changes()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Permissions do not stop root.");
        var (_, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        var before = await Row();
#pragma warning disable CA1416 // Skipped on Windows.
        File.SetUnixFileMode(_volume, UnixFileMode.None);

        await AppApiTests.AssertError(await Ask(phone, copy, backup), HttpStatusCode.ServiceUnavailable, "unavailable");

        File.SetUnixFileMode(_volume, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
#pragma warning restore CA1416
        Assert.Equal(before, await Row());
        Assert.Equal(HttpStatusCode.OK, (await Ask(phone, copy, backup)).StatusCode);
    }

    // The change holds the row of the athlete, the switch comes second: it sees the change.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_change_on_its_way_refuses_the_switch(bool ofTheOutbox)
    {
        var (browser, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("rep_max_records", "after insert");

        var change = Record(browser, ofTheOutbox);
        await UntilSlow();
        var answer = await Ask(phone, copy, backup);

        Assert.Equal(HttpStatusCode.Redirect, (await change).StatusCode);
        await AppApiTests.AssertError(answer, HttpStatusCode.Conflict, "site_changed");
        Assert.Equal(1, await Scalar("select count(*) from rep_max_records"));
        await NoDeadlock();
    }

    // The switch holds the row, the change comes second: it is refused, and not lost, since the phone keeps the entry.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_switch_on_its_way_refuses_the_change(bool ofTheOutbox)
    {
        var (browser, phone) = await Athlete();
        var token = await browser.AntiforgeryToken("/profile");
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("athletes", "after update", "when (old.switched_at is null and new.switched_at is not null)");

        var asked = Ask(phone, copy, backup);
        await UntilSlow();
        var change = await Record(browser, ofTheOutbox, token);

        Assert.Equal(HttpStatusCode.OK, (await asked).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, change.StatusCode);
        Assert.True(change.Headers.Contains(ReadOnlySite.Header));
        Assert.Equal(0, await Scalar("select count(*) from rep_max_records"));
        Assert.Equal(0, await Scalar("select count(*) from applied_operations"));
        await NoDeadlock();
    }

    [Fact]
    public async Task Of_two_phones_at_once_one_switches()
    {
        var (_, phone) = await Athlete();
        var copies = new[] { await Copy(phone), await Copy(phone) };
        var first = await Backup(phone);
        // The next day, or the second would take the place of the first.
        _app.Time.Advance(TimeSpan.FromDays(1));
        var backups = new[] { first, await Backup(phone, 20) };
        await Slow("athletes", "after update", "when (old.switched_at is null and new.switched_at is not null)");

        var answers = await Task.WhenAll(Ask(phone, copies[0], backups[0]), Ask(phone, copies[1], backups[1]));

        var won = Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        await AppApiTests.AssertError(Assert.Single(answers, a => a != won), HttpStatusCode.Conflict, "already_switched");
        Assert.Equal(backups[Array.IndexOf(answers, won)], (await Row("a")).SwitchBackupId);
        await NoDeadlock();
    }

    // One backup of a day is kept: that of another phone takes the place of the one to be named. Asking again with a new one works.
    [Fact]
    public async Task A_backup_replaced_the_same_day_is_asked_for_again()
    {
        var (_, phone) = await Athlete();
        var copy = await Copy(phone);
        var mine = await Backup(phone);
        await Backup(phone, 20);

        await AppApiTests.AssertError(await Ask(phone, copy, mine), HttpStatusCode.Conflict, "backup_needed");

        Assert.Equal(HttpStatusCode.OK, (await Ask(phone, copy, await Backup(phone))).StatusCode);
    }

    [Fact]
    public async Task The_same_request_sent_several_times_at_once_switches_once()
    {
        var (_, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("athletes", "after update", "when (old.switched_at is null and new.switched_at is not null)");

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Ask(phone, copy, backup)));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        Assert.Single((await Task.WhenAll(answers.Select(a => a.Content.ReadAsStringAsync(Cancel)))).Distinct());
        Assert.Single(_app.Logs.Lines, l => l.Contains("switched to the app", StringComparison.Ordinal));
        await NoDeadlock();
    }

    [Fact]
    public async Task A_switch_on_its_way_refuses_a_reset_and_keeps_the_backups()
    {
        var (browser, phone) = await Athlete();
        var token = await browser.AntiforgeryToken("/profile");
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("athletes", "after update", "when (old.switched_at is null and new.switched_at is not null)");

        var asked = Ask(phone, copy, backup);
        await UntilSlow();
        var reset = await browser.Post("/profile/reset", token, ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.OK, (await asked).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await phone.Get($"{Backups}/{backup}")).StatusCode);
        await NoDeadlock();
    }

    [Fact]
    public async Task A_reset_on_its_way_refuses_the_switch()
    {
        var (browser, phone) = await Athlete();
        var token = await browser.AntiforgeryToken("/profile");
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("athletes", "after delete");

        var reset = browser.Post("/profile/reset", token, ("Word", "EFFACER"));
        await UntilSlow();
        var answer = await Ask(phone, copy, backup);

        Assert.Equal(HttpStatusCode.Redirect, (await reset).StatusCode);
        await AppApiTests.AssertError(answer, HttpStatusCode.Forbidden, "unknown_athlete");
        Assert.Equal(0, await Scalar("select count(*) from athletes"));
        await NoDeadlock();
    }

    // The upload may last minutes: neither the switch nor a change of the site waits for it.
    [Fact]
    public async Task A_backup_being_received_holds_nothing_up()
    {
        var (_, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        using var body = new Halves([1, 2, 3, 4]);

        var sent = Send(phone, body, [1, 2, 3, 4]);
        await body.Half.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        Assert.Equal(HttpStatusCode.OK, (await Ask(phone, copy, backup)).StatusCode);
        Assert.False(sent.IsCompleted);
        body.Resume();

        Assert.Equal(HttpStatusCode.Created, (await sent).StatusCode);
        Assert.Equal(backup, (await Row("a")).SwitchBackupId);
    }

    [Fact]
    public async Task An_undo_waits_for_the_switch_and_a_late_repeat_does_not_bring_it_back()
    {
        var (browser, phone) = await Athlete();
        var copy = await Copy(phone);
        var backup = await Backup(phone);
        await Slow("athletes", "after update", "when (old.switched_at is null and new.switched_at is not null)");

        var asked = Ask(phone, copy, backup);
        await UntilSlow();
        var undone = await Undo();

        Assert.Equal(HttpStatusCode.OK, (await asked).StatusCode);
        Assert.Equal(0, undone);
        await AppApiTests.AssertError(await Ask(phone, copy, backup), HttpStatusCode.Conflict, "site_changed");
        Assert.Equal(LogbookPlace.Site, (await Row("a")).Logbook);
        Assert.Equal(HttpStatusCode.Redirect, (await Record(browser)).StatusCode);

        // A new copy and a new backup switch again.
        Assert.Equal(HttpStatusCode.OK, (await Ask(phone, await Copy(phone), await Backup(phone))).StatusCode);
        await NoDeadlock();
    }

    [Fact]
    public async Task Everything_at_once_ends_in_one_state_without_a_circle()
    {
        var (browser, phone) = await Athlete();
        var token = await browser.AntiforgeryToken("/profile");
        var copy = await Copy(phone);
        var backup = await Backup(phone);

        // The next day, or the other backup would take the place of this one.
        _app.Time.Advance(TimeSpan.FromDays(1));
        var changes = Enumerable.Range(0, 6).Select(i => Record(browser, i % 2 == 0, token)).ToList();
        var asked = Enumerable.Range(0, 3).Select(_ => Ask(phone, copy, backup)).ToList();
        var other = Backup(phone, 20);
        await Task.WhenAll([.. changes, .. asked, other]);

        var switched = asked.Select(a => a.Result.StatusCode).Distinct().ToList();
        var kept = changes.Count(c => c.Result.StatusCode == HttpStatusCode.Redirect);
        Assert.Equal(kept, await Scalar("select count(*) from rep_max_records"));
        Assert.All(changes, c => Assert.Contains(c.Result.StatusCode, new[] { HttpStatusCode.Redirect, HttpStatusCode.UnprocessableEntity }));
        // Either the switch came before every change, or a change came before every switch.
        Assert.Equal(kept == 0 ? HttpStatusCode.OK : HttpStatusCode.Conflict, Assert.Single(switched));
        Assert.Equal(kept == 0 ? LogbookPlace.App : LogbookPlace.Site, (await Row("a")).Logbook);
        await NoDeadlock();
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"id":"0197f1c5-0000-7000-8000-000000000001","displayName":"Someone else"}""")]
    [InlineData("8 KiB")]
    public async Task A_new_member_gets_an_athlete_whose_logbook_is_in_the_app(string body)
    {
        var phone = AppBackupsTests.Phone(_app, "a");
        await AppApiTests.AssertError(await phone.Get("/api/v1/me"), HttpStatusCode.Forbidden, "unknown_athlete");

        var answer = await Post(phone, NewAthlete, body == "8 KiB" ? new string(' ', 8192) : body);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var me = await answer.Content.ReadAsStringAsync(Cancel);
        Assert.Equal(await (await phone.Get("/api/v1/me")).Content.ReadAsStringAsync(Cancel), me);
        var site = JsonElement.Parse(me).GetProperty("site");
        Assert.Equal("none", site.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, site.GetProperty("switchedAt").ValueKind);

        // Asked again: the same athlete.
        _app.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(me, await (await Post(phone, NewAthlete, "{}")).Content.ReadAsStringAsync(Cancel));
        Assert.Equal(1, await Scalar("select count(*) from athletes"));
        Assert.Equal(HttpStatusCode.OK, (await phone.Get(Backups)).StatusCode);
        await Backup(phone);
        await AppApiTests.AssertError(await phone.Get("/api/v1/export"), HttpStatusCode.Gone, "no_site_logbook");

        // On the site, they are told where it is.
        var home = await (await _app.SignedInBrowser(StubUser.Member("a"))).Get("/");
        Assert.Equal("/in-the-app", home.Headers.Location?.ToString());
        Assert.Equal(1, await Scalar("select count(*) from athletes"));
    }

    [Theory]
    [InlineData("Alex M.", "alex", "Alex M.")]
    [InlineData(null, "alex", "alex")]
    [InlineData(null, null, "a")]
    public async Task Their_name_is_that_of_the_account_and_never_in_the_logs(string? name, string? login, string expected)
    {
        var claims = new List<(string, object)>();
        if (name is not null)
        {
            claims.Add(("name", name));
        }

        if (login is not null)
        {
            claims.Add(("preferred_username", login));
        }

        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member("a"), "chalker-api", null, [.. claims]));

        var me = await Json(await Post(phone, NewAthlete, "{}"));

        Assert.Equal(expected, me.GetProperty("athlete").GetProperty("displayName").GetString());
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("Alex M.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task For_an_athlete_of_the_site_nothing_changes()
    {
        var (_, phone) = await Athlete();
        var before = await Row();

        var answer = await Post(phone, NewAthlete, "{}");

        Assert.Equal("open", (await Json(answer)).GetProperty("site").GetProperty("state").GetString());
        Assert.Equal(before, await Row());
    }

    [Fact]
    public async Task Nobody_else_gets_an_athlete()
    {
        await AppApiTests.AssertError(await Post(_app.CreateBrowser(), NewAthlete, "{}"), HttpStatusCode.Unauthorized, "invalid_token");
        var stranger = _app.CreateBrowser();
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(StubUser.Member("a") with { Groups = [] }, "chalker-api"));
        await AppApiTests.AssertError(await Post(stranger, NewAthlete, "{}"), HttpStatusCode.Forbidden, "not_a_member");
        await AppApiTests.AssertError(await Post(AppBackupsTests.Phone(_app, "a"), NewAthlete, new string(' ', 8193)), HttpStatusCode.RequestEntityTooLarge, "too_large");

        Assert.Equal(0, await Scalar("select count(*) from athletes"));
    }

    [Fact]
    public async Task An_athlete_asked_for_several_times_at_once_is_created_once()
    {
        var phone = AppBackupsTests.Phone(_app, "a");
        await phone.Get("/api/v1/me");
        await Slow("athletes", "after insert");

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Post(phone, NewAthlete, "{}")));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        Assert.Single((await Task.WhenAll(answers.Select(a => a.Content.ReadAsStringAsync(Cancel)))).Distinct());
        Assert.Equal(1, await Scalar("select count(*) from athletes"));
    }

    [Fact]
    public async Task Without_backups_there_is_no_switch_and_a_new_member_still_gets_an_athlete()
    {
        await using var app = new ChalkerFactory(postgres) { Settings = { ["Chalker:Api:Audience"] = "chalker-api" } };
        await app.InitializeAsync();
        await app.SignedInBrowser(StubUser.Member("a"));

        await AppApiTests.AssertError(await Post(AppBackupsTests.Phone(app, "a"), Switch, "{}"), HttpStatusCode.NotFound, "not_found");
        Assert.Equal(HttpStatusCode.OK, (await Post(AppBackupsTests.Phone(app, "b"), NewAthlete, "{}")).StatusCode);
    }

    private async Task<(HttpClient Browser, HttpClient Phone)> Athlete(string subject = "a") =>
        (await _app.SignedInBrowser(StubUser.Member(subject)), AppBackupsTests.Phone(_app, subject));

    private static async Task<string> Copy(HttpClient phone)
    {
        var export = await phone.Get("/api/v1/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        return (await Json(export)).GetProperty("copy").GetString()!;
    }

    private static async Task<Guid> Backup(HttpClient phone, int size = 10)
    {
        var content = RandomNumberGenerator.GetBytes(size);
        var sent = await Send(phone, new ByteArrayContent(content), content);
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        return (await Json(sent)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> Send(HttpClient phone, HttpContent body, byte[] content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Backups, UriKind.Relative)) { Content = body };
        request.Headers.Add("Chalker-Backup-Format", "1");
        request.Headers.Add("Chalker-Backup-Sha256", Convert.ToHexStringLower(SHA256.HashData(content)));
        return Task.Run(() => phone.SendAsync(request, Cancel), Cancel);
    }

    private static Task<HttpResponseMessage> Ask(HttpClient phone, string copy, Guid backup) =>
        Task.Run(() => phone.PostAsJsonAsync(new Uri(Switch, UriKind.Relative), new { copy, backup }, Cancel), Cancel);

    private static Task<HttpResponseMessage> Post(HttpClient phone, string path, string body) =>
        Task.Run(() => phone.PostAsync(new Uri(path, UriKind.Relative), new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Cancel), Cancel);

    private async Task<HttpResponseMessage> Record(HttpClient browser, bool ofTheOutbox = false, string? token = null)
    {
        token ??= await browser.AntiforgeryToken("/profile");
        var lift = await Db(db => db.Movements.Where(m => m.IsLift).OrderBy(m => m.NameKey).Select(m => m.Id).FirstAsync(Cancel));
        var fields = new List<(string, string)> { ("Lift", lift.ToString()), ("Reps", "1"), ("Load", "100"), ("Date", "2027-01-12") };
        if (ofTheOutbox)
        {
            fields.Add(("Operation", Guid.NewGuid().ToString()));
        }

        return await browser.Post("/prs/new", token, [.. fields]);
    }

    private async Task<int> Undo()
    {
        var id = (await Row("a")).Id;
        using var output = new StringWriter();
        return await SwitchCommand.Run(["undo", id.ToString()], _app.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(), _app.Time, output, output);
    }

    private static async Task<string> Site(HttpClient phone) => (await Json(await phone.Get("/api/v1/me"))).GetProperty("site").GetRawText();

    private static async Task<JsonElement> Json(HttpResponseMessage response) => JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel));

    private Task<Athlete> Row(string subject) => Db(db => db.Athletes.AsNoTracking().SingleAsync(a => a.Subject == subject, Cancel));

    /// <summary>Everything that the site has of the athletes.</summary>
    private Task<string> Row() => Db(db => db.Database.SqlQueryRaw<string>("select string_agg(a::text, ';' order by subject) as \"Value\" from athletes a").SingleAsync(Cancel));

    private Task<long> Scalar(string sql) => Db(async db =>
    {
        await db.Database.OpenConnectionAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection());
        return (long)(await command.ExecuteScalarAsync(Cancel))!;
    });

    private Task<int> Set(string columns) => Execute($"update athletes set {columns} where subject = 'a'");

    private Task<int> Execute(string sql) => Db(db => db.Database.ExecuteSqlRawAsync(sql, Cancel));

    /// <summary>Whoever writes this table stops there for a while, with the locks that they hold by then.</summary>
    private async Task Slow(string table, string when, string condition = "")
    {
        await Execute("create function slow() returns trigger language plpgsql as $$ begin perform pg_sleep(1); return null; end $$");
        // After the check of the foreign keys, whose triggers come first by their names.
        await Execute($"create trigger zz_slow {when} on {table} for each row {condition} execute function slow()");
    }

    private async Task UntilSlow()
    {
        for (var i = 0; i < 500; i++)
        {
            if (await Scalar("select count(*) from pg_stat_activity where datname = current_database() and wait_event = 'PgSleep'") > 0)
            {
                return;
            }

            await Task.Delay(10, Cancel);
        }

        Assert.Fail("Nothing was on its way.");
    }

    private async Task NoDeadlock() => Assert.Equal(0, await Scalar("select deadlocks from pg_stat_database where datname = current_database()"));

    private async Task<T> Db<T>(Func<ChalkerDbContext, Task<T>> work)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    /// <summary>A body that stops halfway until it is told to go on.</summary>
    private sealed class Halves(byte[] content) : HttpContent
    {
        private readonly TaskCompletionSource _half = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _resumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Half => _half.Task;

        public void Resume() => _resumed.TrySetResult();

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(content.AsMemory(0, content.Length / 2));
            await stream.FlushAsync();
            _half.TrySetResult();
            await _resumed.Task;
            await stream.WriteAsync(content.AsMemory(content.Length / 2));
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
