using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #1092: the server keeps the encrypted backups of the phones, which it cannot read.
public class AppBackupsTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Audience = "chalker-api";
    private const string Backups = "/api/v1/backups";
    private const int MaxBytes = 100_000;
    private const int MaxAthleteBytes = 250_000;

    private readonly string _volume = Directory.CreateTempSubdirectory("chalker-backups-").FullName;
    private readonly ChalkerFactory _app = new(postgres);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Api:Audience"] = Audience;
        _app.Settings["Chalker:Backups:Path"] = _volume;
        _app.Settings["Chalker:Backups:MaxBytes"] = MaxBytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _app.Settings["Chalker:Backups:MaxAthleteBytes"] = MaxAthleteBytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        if (Directory.Exists(_volume))
        {
            Allow(_volume);
            Array.ForEach(Directory.GetDirectories(_volume), Allow);
            Directory.Delete(_volume, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task A_backup_is_sent_listed_read_and_deleted()
    {
        var phone = await Phone("a");
        var content = Bytes(70_000);
        Assert.Empty(await List(phone));

        var sent = await Send(phone, content, format: 3);

        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        Assert.True(sent.Headers.CacheControl!.NoStore);
        var backup = Assert.Single(await List(phone));
        Assert.Equal(sent.Headers.Location!.ToString(), $"{Backups}/{backup.Id}");
        Assert.Equal(backup, Entry(JsonElement.Parse(await sent.Content.ReadAsStringAsync(Cancel))));
        Assert.Equal((70_000, 3, Hash(content)), (backup.Size, backup.Format, backup.Sha256));
        Assert.Equal(_app.Time.GetUtcNow(), backup.ReceivedAt, TimeSpan.FromMilliseconds(1));

        var read = await phone.Get($"{Backups}/{backup.Id}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal("application/octet-stream", read.Content.Headers.ContentType!.MediaType);
        Assert.Equal(70_000, read.Content.Headers.ContentLength);
        Assert.Equal("3", Assert.Single(read.Headers.GetValues("Chalker-Backup-Format")));
        Assert.Equal(Hash(content), Assert.Single(read.Headers.GetValues("Chalker-Backup-Sha256")));
        Assert.Equal(content, await read.Content.ReadAsByteArrayAsync(Cancel));

        Assert.Equal(HttpStatusCode.NoContent, (await Delete(phone, backup.Id)).StatusCode);
        await AppApiTests.AssertError(await phone.Get($"{Backups}/{backup.Id}"), HttpStatusCode.NotFound, "not_found");
        await AppApiTests.AssertError(await Delete(phone, backup.Id), HttpStatusCode.NotFound, "not_found");
        Assert.Empty(await List(phone));
    }

    [Fact]
    public async Task Another_athletes_backup_is_404_and_stays()
    {
        var (a, b) = (await Phone("a"), await Phone("b"));
        var content = Bytes(500);
        await Send(a, content);
        var backup = Assert.Single(await List(a));

        // Nothing in the request names another athlete's folder.
        Assert.Empty(await List(b, "?athlete=a&path=../a"));
        await AppApiTests.AssertError(await b.Get($"{Backups}/{backup.Id}"), HttpStatusCode.NotFound, "not_found");
        await AppApiTests.AssertError(await Delete(b, backup.Id), HttpStatusCode.NotFound, "not_found");
        await Send(b, Bytes(600));

        Assert.Equal(backup, Assert.Single(await List(a)));
        Assert.Equal(content, await (await a.Get($"{Backups}/{backup.Id}")).Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal(600, Assert.Single(await List(b)).Size);
    }

    [Theory]
    [InlineData("/api/v1/backups/not-an-id")]
    [InlineData("/api/v1/backups/..%2F..%2Fetc%2Fpasswd")]
    [InlineData("/api/v1/backups/%2e%2e")]
    public async Task What_is_not_an_identifier_is_404(string path) =>
        await AppApiTests.AssertError(await (await Phone("a")).Get(path), HttpStatusCode.NotFound, "not_found");

    [Theory]
    [InlineData(null, "")]
    [InlineData("0", "")]
    [InlineData("-1", "")]
    [InlineData("one", "")]
    [InlineData("99999999999", "")]
    [InlineData("1", null)]
    [InlineData("1", "abc")]
    [InlineData("1", "zz")]
    public async Task Without_a_format_and_a_checksum_nothing_is_read(string? format, string? hash)
    {
        var phone = await Phone("a");
        var content = Bytes(10);
        hash = hash switch { "" => Hash(content), "zz" => new string('z', 64), _ => hash };

        await AppApiTests.AssertError(await Send(phone, new ByteArrayContent(content), format, hash), HttpStatusCode.BadRequest, "bad_request");

        AssertNothingStored();
    }

    [Theory]
    [InlineData(Length.True)]
    [InlineData(Length.TooSmall)]
    [InlineData(Length.Absent)]
    public async Task A_backup_over_the_limit_is_refused_whatever_length_it_announces(Length length)
    {
        var phone = await Phone("a");
        await Send(phone, Bytes(MaxBytes));
        var good = Assert.Single(await List(phone));

        var content = Bytes(MaxBytes + 1);
        var body = new Body(content, length);
        await AppApiTests.AssertError(await Send(phone, body, "1", Hash(content)), HttpStatusCode.RequestEntityTooLarge, "too_large");

        Assert.Equal(good, Assert.Single(await List(phone)));
        AssertFiles(1);
    }

    [Fact]
    public async Task A_body_that_never_ends_is_cut_at_the_limit()
    {
        var phone = await Phone("a");
        var body = new Body(Bytes(1000), Length.Absent, repeat: 10_000);

        await AppApiTests.AssertError(await Send(phone, body, "1", Hash([])), HttpStatusCode.RequestEntityTooLarge, "too_large");

        AssertNothingStored();
    }

    [Theory]
    [InlineData(Length.True)]
    [InlineData(Length.TooSmall)]
    [InlineData(Length.Absent)]
    public async Task An_athletes_backups_stay_under_their_share_without_touching_another_athletes(Length length)
    {
        var (phone, other) = (await Phone("a"), await Phone("b"));
        foreach (var _ in Enumerable.Range(0, 2))
        {
            await Send(phone, Bytes(MaxBytes));
            _app.Time.Advance(TimeSpan.FromDays(1));
        }

        var before = await List(phone);
        var content = Bytes(MaxAthleteBytes - (2 * MaxBytes) + 1);
        await AppApiTests.AssertError(await Send(phone, new Body(content, length), "1", Hash(content)), HttpStatusCode.Conflict, "backups_full");
        Assert.Equal(before, await List(phone));

        Assert.Equal(HttpStatusCode.Created, (await Send(other, content)).StatusCode);
        // What fits is taken, and then replaced the same day: the one that goes does not count.
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, content[1..])).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, content[1..])).StatusCode);
        await AppApiTests.AssertError(await Send(phone, content), HttpStatusCode.Conflict, "backups_full");
        Assert.Equal(3, (await List(phone)).Count);

        // Deleting one makes room.
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(phone, before[0].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, content)).StatusCode);
    }

    [Fact]
    public async Task An_interrupted_upload_leaves_the_good_backup_and_no_file()
    {
        var phone = await Phone("a");
        await Send(phone, Bytes(500));
        var good = Assert.Single(await List(phone));

        var content = Bytes(50_000);
        await Assert.ThrowsAnyAsync<Exception>(() => Send(phone, new Body(content, Length.True, breakAt: 30_000), "1", Hash(content)));

        await WaitForFiles(1);
        Assert.Equal(good, Assert.Single(await List(phone)));
        // The phone tries again at once.
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, content)).StatusCode);
        Assert.Equal(50_000, Assert.Single(await List(phone)).Size);
    }

    [Theory]
    [InlineData("changed")]
    [InlineData("shorter")]
    [InlineData("empty")]
    public async Task A_body_that_is_not_what_was_sent_replaces_nothing(string damage)
    {
        var phone = await Phone("a");
        await Send(phone, Bytes(500));
        var good = Assert.Single(await List(phone));

        var content = Bytes(5000);
        var hash = Hash(content);
        content[100] ^= 1;
        content = damage switch { "shorter" => content[..4000], "empty" => [], _ => content };
        hash = damage == "empty" ? Hash([]) : hash;
        await AppApiTests.AssertError(await Send(phone, new ByteArrayContent(content), "1", hash), HttpStatusCode.UnprocessableEntity, "damaged");

        Assert.Equal(good, Assert.Single(await List(phone)));
        AssertFiles(1);
    }

    [Fact]
    public async Task Of_two_uploads_at_the_same_time_the_second_is_refused_and_the_first_is_whole()
    {
        var (phone, other) = (await Phone("a"), await Phone("b"));
        var content = Bytes(50_000);
        var body = new Body(content, Length.True, pauseAt: 20_000);
        var first = Send(phone, body, "1", Hash(content));
        await body.Paused.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await WaitForFiles(1);

        // However long the body takes, it holds no transaction, so no lock.
        Assert.Equal(0, await Scalar("select count(*) from pg_stat_activity where datname = current_database() and state like 'idle in transaction%'"));
        await AppApiTests.AssertError(await Send(phone, Bytes(10)), HttpStatusCode.TooManyRequests, "busy");
        Assert.Empty(await List(phone));
        // Another athlete does not wait.
        Assert.Equal(HttpStatusCode.Created, (await Send(other, Bytes(10))).StatusCode);

        body.Resume();
        Assert.Equal(HttpStatusCode.Created, (await first).StatusCode);
        Assert.Equal(Hash(content), Assert.Single(await List(phone)).Sha256);
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, Bytes(10))).StatusCode);
    }

    [Fact]
    public async Task A_phone_that_goes_silent_is_given_up_and_can_send_again()
    {
        var phone = await Phone("a");
        var content = Bytes(50_000);
        var body = new Body(content, Length.True, pauseAt: 20_000);
        var silent = Send(phone, body, "1", Hash(content));
        await body.Paused.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await WaitForFiles(1);

        _app.Time.Advance(TimeSpan.FromSeconds(31));

        try
        {
            await AppApiTests.AssertError(await silent.WaitAsync(TimeSpan.FromSeconds(10), Cancel), HttpStatusCode.RequestTimeout, "timeout");
        }
        finally
        {
            body.Resume();
        }

        await WaitForFiles(0);
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, content)).StatusCode);
    }

    // Two pods serve at once during a rollout: they share the database and the volume, and no memory.
    [Fact]
    public async Task Many_uploads_at_once_to_two_pods_leave_one_whole_backup_for_the_day()
    {
        await using var other = OtherPod();
        HttpClient[] phones = [await Phone("a"), Phone(other, "a")];
        var answers = await Task.WhenAll(Enumerable.Range(1, 40).Select(i => Send(phones[i % 2], Bytes(i * 1000))));

        Assert.All(answers, a => Assert.Contains(a.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.TooManyRequests }));
        var backup = Assert.Single(await List(phones[0]));
        var content = await (await phones[1].Get($"{Backups}/{backup.Id}")).Content.ReadAsByteArrayAsync(Cancel);
        Assert.Equal((backup.Size, backup.Sha256), (content.Length, Hash(content)));
        AssertFiles(1);
    }

    [Fact]
    public async Task A_list_read_while_a_backup_is_replaced_is_never_empty()
    {
        await using var other = OtherPod();
        var (phone, reader) = (await Phone("a"), Phone(other, "a"));
        await Send(phone, Bytes(10));

        var reading = Task.Run(
            async () =>
            {
                for (var i = 0; i < 500; i++)
                {
                    Assert.Single(await List(reader));
                }
            },
            Cancel);
        var replaced = 0;
        while (!reading.IsCompleted)
        {
            Assert.Equal(HttpStatusCode.Created, (await Send(phone, Bytes(10))).StatusCode);
            replaced++;
        }

        await reading;
        Assert.InRange(replaced, 2, int.MaxValue);
    }

    // The clock of the first pod is a day ahead.
    [Fact]
    public async Task The_newest_is_the_one_received_last_even_when_the_clock_goes_back()
    {
        await using var ahead = OtherPod();
        ahead.Time.Advance(TimeSpan.FromDays(1));
        var phone = await Phone("a");
        await Send(Phone(ahead, "a"), Bytes(1));

        await Send(phone, Bytes(2));
        Assert.Equal(2, (await List(phone))[0].Size);
        await Send(phone, Bytes(3));
        Assert.Equal([3, 1], (await List(phone)).Select(b => b.Size));
        // Each says when it was really received, by the clock of the time.
        Assert.Equal(_app.Time.GetUtcNow(), (await List(phone))[0].ReceivedAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task One_upload_with_the_clock_ahead_does_not_cost_the_days_after_it()
    {
        await using var ahead = OtherPod();
        ahead.Time.SetUtcNow(new DateTimeOffset(2027, 7, 1, 10, 0, 0, TimeSpan.Zero));
        var phone = await Phone("a");
        // Monday 7 to Friday 11 June, one 20 days ahead, then Saturday 12 to Monday 21.
        for (var day = 7; day <= 21; day++)
        {
            await SendAt(phone, $"2027-06-{day:00}T10:00Z", 600 + day);
            if (day == 11)
            {
                Assert.Equal(HttpStatusCode.Created, (await Send(Phone(ahead, "a"), Bytes(701))).StatusCode);
            }
        }

        // The last 7 days, then the last of the week before and the one of 1 July, in the order they came.
        Assert.Equal([621, 620, 619, 618, 617, 616, 615, 613, 701], (await List(phone)).Select(b => b.Size));
    }

    [Fact]
    public async Task The_newest_of_a_day_replaces_the_others_in_the_time_zone_of_the_athlete()
    {
        var phone = await Phone("a");
        // Paris, the configured zone: Sunday 20 June 2027 ends at 22:00 UTC.
        foreach (var (at, size) in new[] { ("2027-06-20T10:00Z", 1), ("2027-06-20T21:59Z", 2), ("2027-06-20T22:00Z", 3), ("2027-06-21T21:59Z", 4) })
        {
            await SendAt(phone, at, size);
        }

        Assert.Equal([4, 2], (await List(phone)).Select(b => b.Size));

        // In Los Angeles, that Sunday goes on until 07:00 UTC on Monday.
        var browser = await _app.SignedInBrowser(StubUser.Member("west"));
        var saved = await browser.Post("/profile/time-zone", await browser.AntiforgeryToken("/profile/time-zone"), ("Zone", "America/Los_Angeles"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var west = Phone(_app, "west");
        foreach (var (at, size) in new[] { ("2027-06-28T06:00Z", 1), ("2027-06-28T06:59Z", 2), ("2027-06-28T07:00Z", 3) })
        {
            await SendAt(west, at, size);
        }

        Assert.Equal([3, 2], (await List(west)).Select(b => b.Size));
    }

    [Fact]
    public async Task The_rotation_across_weeks_and_a_clock_change_removes_the_files()
    {
        var phone = await Phone("a");
        // At 23:30 in Paris every day from 1 March to Wednesday 7 April 2027, the clock changing on 28 March.
        for (var day = new DateOnly(2027, 3, 1); day <= new DateOnly(2027, 4, 7); day = day.AddDays(1))
        {
            await SendAt(phone, $"{day:yyyy-MM-dd}T{(day < new DateOnly(2027, 3, 28) ? "22" : "21")}:30Z", (day.Month * 100) + day.Day);
        }

        Assert.Equal([407, 406, 405, 404, 403, 402, 401, 328, 321], (await List(phone)).Select(b => b.Size));
        AssertFiles(9);
    }

    [Fact]
    public async Task What_a_stopped_server_left_is_never_listed_and_goes_a_day_later()
    {
        var phone = await Phone("a");
        await Send(phone, Bytes(10));
        await File.WriteAllBytesAsync(Path.Combine(_volume, Guid.CreateVersion7() + ".partial"), Bytes(5), Cancel);

        await Send(phone, Bytes(10));
        Assert.Single(await List(phone));
        AssertFiles(2);

        _app.Time.Advance(TimeSpan.FromDays(2));
        await Send(phone, Bytes(10));
        Assert.Equal(2, (await List(phone)).Count);
        AssertFiles(2);
    }

    // #554: the reset deletes everything the athlete owns.
    [Fact]
    public async Task Resetting_the_account_deletes_its_backups_and_no_others()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var (a, b) = (Phone(_app, "a"), await Phone("b"));
        await Send(a, Bytes(10));
        await Send(b, Bytes(20));
        // One under way does not come back after the reset.
        var content = Bytes(50_000);
        var body = new Body(content, Length.True, pauseAt: 20_000);
        var late = Send(a, body, "1", Hash(content));
        await body.Paused.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await WaitForFiles(3);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));
        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), reset.Headers.Location!.ToString(), StringComparison.Ordinal);
        body.Resume();

        await AppApiTests.AssertError(await late, HttpStatusCode.Forbidden, "unknown_athlete");
        await AppApiTests.AssertError(await a.Get(Backups), HttpStatusCode.Forbidden, "unknown_athlete");
        AssertFiles(1);
        Assert.Single(Directory.GetDirectories(_volume));
        Assert.Equal(20, Assert.Single(await List(b)).Size);

        await _app.SignIn(browser, StubUser.Member("a"));
        Assert.Empty(await List(a));
    }

    // The reset is held in its commit, where the athlete is still there for everyone else.
    [Fact]
    public async Task An_upload_to_another_pod_during_a_reset_leaves_nothing_behind()
    {
        await using var other = OtherPod();
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        await Send(Phone(_app, "a"), Bytes(10));
        await using var gate = new NpgsqlConnection(await ConnectionString());
        await gate.OpenAsync(Cancel);
        await Execute(gate, "select pg_advisory_lock(1)");
        await AtCommitOfAReset("perform pg_advisory_xact_lock(1);");

        var antiforgery = await browser.AntiforgeryToken("/profile");
        var reset = browser.Post("/profile/reset", antiforgery, ("Word", "EFFACER"));
        await WaitForLocks(1);
        var late = Send(Phone(other, "a"), Bytes(20));
        await Task.WhenAny(late, WaitForLocks(2));
        await Execute(gate, "select pg_advisory_unlock(1)");

        Assert.Equal(HttpStatusCode.Redirect, (await reset).StatusCode);
        await AppApiTests.AssertError(await late, HttpStatusCode.Forbidden, "unknown_athlete");
        Assert.Empty(Directory.GetFileSystemEntries(_volume));
    }

    // #1139: a save of the site takes the athlete's row, as the backups do.
    [Fact]
    public async Task A_long_upload_does_not_hold_up_a_change_on_the_site()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var content = Bytes(50_000);
        var body = new Body(content, Length.True, pauseAt: 20_000);
        var upload = Send(Phone(_app, "a"), body, "1", Hash(content));
        await body.Paused.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await WaitForFiles(1);

        var saved = await browser.Post("/profile/height", await browser.AntiforgeryToken("/profile"), ("Height", "180")).WaitAsync(TimeSpan.FromSeconds(30), Cancel);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.False(upload.IsCompleted);
        body.Resume();
        Assert.Equal(HttpStatusCode.Created, (await upload).StatusCode);
    }

    [Fact]
    public async Task Changes_backups_and_a_reset_at_once_never_wait_for_each_other_in_a_circle()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(_app, "a");
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Text("select id::text from movements where is_lift order by name_key limit 1");

        // As the outbox sends them: the operation is written before the row of the athlete is taken.
        Task<HttpResponseMessage> Record() => browser.Post("/prs/new", token, ("Operation", Guid.NewGuid().ToString()), ("Lift", lift), ("Reps", "1"), ("Load", "100"), ("Date", "2026-01-05"));
        for (var round = 0; round < 5; round++)
        {
            var changes = Enumerable.Range(0, 6).Select(_ => Record()).ToList();
            var answers = await Task.WhenAll([.. changes, Send(phone, Bytes(10)), phone.Get(Backups), phone.Get(Backups)]);
            Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Created or HttpStatusCode.OK, $"{a.RequestMessage!.RequestUri} answered {(int)a.StatusCode}"));
        }

        var last = Enumerable.Range(0, 6).Select(_ => Record()).ToList();
        var reset = await browser.Post("/profile/reset", token, ("Word", "EFFACER"));
        await Task.WhenAll(last);

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal(0, await Scalar("select count(*) from athletes"));
        Assert.Equal(0, await Scalar("select deadlocks from pg_stat_database where datname = current_database()"));
        AssertNothingStored();
    }

    // The operation of an entry refers to the athlete, which holds their row in its own way: written before that row is taken,
    // it made the entry and the reset wait for each other.
    [Fact]
    public async Task An_entry_of_the_outbox_on_its_way_does_not_stop_a_reset()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var token = await browser.AntiforgeryToken("/profile");
        var lift = await Text("select id::text from movements where is_lift order by name_key limit 1");
        await using var connection = new NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        await Execute(connection, "create function slow() returns trigger language plpgsql as $$ begin perform pg_sleep(1.5); return null; end $$");
        // After the check of the foreign key, whose trigger comes first by its name.
        await Execute(connection, "create trigger zz_slow after insert on applied_operations for each row execute function slow()");

        var entry = browser.Post("/prs/new", token, ("Operation", Guid.NewGuid().ToString()), ("Lift", lift), ("Reps", "1"), ("Load", "100"), ("Date", "2026-01-05"));
        for (var i = 0; i < 200 && await Scalar("select count(*) from pg_stat_activity where datname = current_database() and wait_event = 'PgSleep'") == 0; i++)
        {
            await Task.Delay(20, Cancel);
        }

        var reset = await browser.Post("/profile/reset", token, ("Word", "EFFACER"));

        Assert.Equal((HttpStatusCode.Redirect, HttpStatusCode.Redirect), ((await entry).StatusCode, reset.StatusCode));
        Assert.Equal(0, await Scalar("select count(*) from athletes"));
        Assert.Equal(0, await Scalar("select deadlocks from pg_stat_database where datname = current_database()"));
    }

    [Fact]
    public async Task A_reset_that_fails_in_its_commit_keeps_the_backups()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(_app, "a");
        await Send(phone, Bytes(10));
        var before = await List(phone);
        await AtCommitOfAReset("raise exception 'made up';");

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.InternalServerError, reset.StatusCode);
        Assert.Equal(before, await List(phone));
        // What the failed reset left does not cost the athlete their backups later.
        _app.Time.Advance(TimeSpan.FromDays(2));
        await Send(phone, Bytes(20));
        Assert.Equal([20, 10], (await List(phone)).Select(b => b.Size));
        AssertFiles(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reset_that_Open_Wearables_refuses_leaves_no_mark(bool volumeClosed)
    {
        Assert.SkipWhen(volumeClosed && (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess), "Permissions do not stop root.");
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        var marks = 0;
        _app.Wearables = new Refusal(() =>
        {
            marks = Directory.GetFiles(_volume, "*.reset").Length;
            if (volumeClosed)
            {
                SetMode(_volume, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
        });
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(_app, "a");
        await Send(phone, Bytes(10));
        await using (var connection = new NpgsqlConnection(await ConnectionString()))
        {
            await connection.OpenAsync(Cancel);
            await Execute(connection, "update athletes set wearables_user_id = gen_random_uuid()");
        }

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(1, marks);
        // One that cannot be removed changes nothing for the athlete: an upload drops it a day later.
        Assert.Equal(volumeClosed ? 1 : 0, Directory.GetFiles(_volume, "*.reset").Length);
        Assert.Single(await List(phone));
    }

    // A mark alone deletes nothing: the reset it announced did not happen.
    [Fact]
    public async Task An_old_mark_of_an_athlete_who_is_still_there_goes_and_their_backups_stay()
    {
        var (phone, other) = (await Phone("a"), await Phone("b"));
        await Send(phone, Bytes(10));
        var before = await List(phone);
        var mark = Assert.Single(Directory.GetDirectories(_volume)) + ".reset";
        await File.WriteAllBytesAsync(mark, [], Cancel);

        _app.Time.Advance(TimeSpan.FromDays(2));
        await Send(other, Bytes(20));

        Assert.False(File.Exists(mark));
        Assert.Equal(before, await List(phone));
    }

    // The server stopped after the commit of a reset, before it removed the files.
    [Fact]
    public async Task What_a_reset_did_not_remove_goes_with_a_later_backup_of_anyone()
    {
        var (gone, other) = (Guid.CreateVersion7(), await Phone("b"));
        Directory.CreateDirectory(Path.Combine(_volume, $"{gone}"));
        await File.WriteAllBytesAsync(Path.Combine(_volume, $"{gone}", $"{Guid.CreateVersion7()}.backup"), Bytes(50), Cancel);
        await File.WriteAllBytesAsync(Path.Combine(_volume, $"{gone}.reset"), [], Cancel);
        // Without its mark, a folder of nobody stays: the database may have been restored from an older dump.
        Directory.CreateDirectory(Path.Combine(_volume, $"{Guid.CreateVersion7()}"));

        _app.Time.Advance(TimeSpan.FromDays(2));
        await Send(other, Bytes(10));

        AssertFiles(1);
        Assert.Equal(2, Directory.GetDirectories(_volume).Length);
    }

    [Theory]
    [InlineData(false, UnixFileMode.None)]
    [InlineData(false, UnixFileMode.UserRead)]
    [InlineData(false, UnixFileMode.UserExecute)]
    [InlineData(true, UnixFileMode.None)]
    [InlineData(true, UnixFileMode.UserRead)]
    public async Task A_volume_that_cannot_be_read_is_503_and_nothing_is_reset(bool folder, UnixFileMode mode)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Permissions do not stop root.");
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(_app, "a");
        await Send(phone, Bytes(10));
        var backup = Assert.Single(await List(phone));
        var closed = folder ? Assert.Single(Directory.GetDirectories(_volume)) : _volume;
        SetMode(closed, mode);

        // Entering without listing is enough to read one of a known name.
        if (mode != UnixFileMode.UserExecute)
        {
            await AppApiTests.AssertError(await phone.Get(Backups), HttpStatusCode.ServiceUnavailable, "unavailable");
            await AppApiTests.AssertError(await phone.Get($"{Backups}/{backup.Id}"), HttpStatusCode.ServiceUnavailable, "unavailable");
        }

        await AppApiTests.AssertError(await Send(phone, Bytes(10)), HttpStatusCode.ServiceUnavailable, "unavailable");
        if (mode != UnixFileMode.UserExecute)
        {
            await AppApiTests.AssertError(await Delete(phone, backup.Id), HttpStatusCode.ServiceUnavailable, "unavailable");
        }

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.InternalServerError, reset.StatusCode);

        Allow(closed);
        Assert.Equal(backup, Assert.Single(await List(phone)));
    }

    // An empty list would tell the phone that its backups are gone.
    [Fact]
    public async Task Without_its_volume_every_address_is_503_and_nothing_is_reset()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = Phone(_app, "a");
        Directory.Delete(_volume, recursive: true);

        await AppApiTests.AssertError(await phone.Get(Backups), HttpStatusCode.ServiceUnavailable, "unavailable");
        await AppApiTests.AssertError(await Send(phone, Bytes(10)), HttpStatusCode.ServiceUnavailable, "unavailable");
        await AppApiTests.AssertError(await Send(phone, Bytes(10)), HttpStatusCode.ServiceUnavailable, "unavailable");
        await AppApiTests.AssertError(await phone.Get($"{Backups}/{Guid.CreateVersion7()}"), HttpStatusCode.ServiceUnavailable, "unavailable");
        await AppApiTests.AssertError(await Delete(phone, Guid.CreateVersion7()), HttpStatusCode.ServiceUnavailable, "unavailable");
        Assert.False(Directory.Exists(_volume));

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.InternalServerError, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await phone.Get("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Neither_the_log_nor_a_file_name_says_more_than_identifiers()
    {
        var phone = await Phone("a");
        var content = Encoding.ASCII.GetBytes("made-up-content-of-a-backup");
        await Send(phone, content);
        var backup = Assert.Single(await List(phone));
        await phone.Get($"{Backups}/{backup.Id}");

        var file = Assert.Single(Directory.GetFiles(_volume, "*", SearchOption.AllDirectories));
        Assert.Matches("^[0-9a-f-]{36}/[0-9a-f-]{36}\\.backup$", Path.GetRelativePath(_volume, file));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Backup of 27 bytes stored, 0 older one(s) removed", StringComparison.Ordinal));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("GET /api/v1/backups/{id:guid} answered 200", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("made-up-content", StringComparison.Ordinal) || l.Contains(backup.Sha256, StringComparison.Ordinal));
    }

    public enum Length
    {
        True,
        TooSmall,
        Absent,
    }

    internal static byte[] Bytes(int size) => RandomNumberGenerator.GetBytes(size);

    internal static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    internal static Task<HttpResponseMessage> Send(HttpClient phone, byte[] content, int format = 1) =>
        Send(phone, new ByteArrayContent(content), format.ToString(System.Globalization.CultureInfo.InvariantCulture), Hash(content));

    internal static HttpClient Phone(ChalkerFactory app, string subject)
    {
        var phone = app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", app.Idp.AccessToken(StubUser.Member(subject), Audience));
        return phone;
    }

    private static Task<HttpResponseMessage> Send(HttpClient phone, HttpContent content, string? format, string? hash)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Backups, UriKind.Relative)) { Content = content };
        if (format is not null)
        {
            request.Headers.Add("Chalker-Backup-Format", format);
        }

        if (hash is not null)
        {
            request.Headers.Add("Chalker-Backup-Sha256", hash);
        }

        return phone.SendAsync(request, Cancel);
    }

    private static Task<HttpResponseMessage> Delete(HttpClient phone, Guid id) => phone.DeleteAsync(new Uri($"{Backups}/{id}", UriKind.Relative), Cancel);

    private static async Task<List<Listed>> List(HttpClient phone, string query = "")
    {
        var response = await phone.Get(Backups + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel)).GetProperty("backups").EnumerateArray().Select(Entry)];
    }

    private static Listed Entry(JsonElement backup) => new(
        backup.GetProperty("id").GetGuid(),
        backup.GetProperty("receivedAt").GetDateTimeOffset(),
        backup.GetProperty("size").GetInt64(),
        backup.GetProperty("format").GetInt32(),
        backup.GetProperty("sha256").GetString()!);

    private async Task<HttpClient> Phone(string subject)
    {
        await _app.SignedInBrowser(StubUser.Member(subject));
        return Phone(_app, subject);
    }

    private async Task SendAt(HttpClient phone, string instant, int size)
    {
        _app.Time.SetUtcNow(DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(HttpStatusCode.Created, (await Send(phone, Bytes(size))).StatusCode);
    }

    /// <summary>A second pod: its own memory and clock, the database and the volume of the first.</summary>
    private ChalkerFactory OtherPod()
    {
        var pod = new ChalkerFactory(postgres);
        foreach (var (key, value) in _app.Settings)
        {
            pod.Settings[key] = value;
        }

        using var scope = _app.Services.CreateScope();
        pod.Settings["Chalker:Database:Name"] = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.GetDbConnection().Database;
        return pod;
    }

    private async Task<string> ConnectionString()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.GetDbConnection().Database;
        return new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
    }

    /// <summary>Runs in the commit of the transaction that deletes an athlete, after everything the application does in it.</summary>
    private async Task AtCommitOfAReset(string statement)
    {
        await using var connection = new NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        await Execute(connection, $"""
            create function at_commit() returns trigger language plpgsql as $$ begin {statement} return null; end $$;
            create constraint trigger at_commit after delete on athletes deferrable initially deferred for each row execute function at_commit();
            """);
    }

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private async Task<string> Text(string sql)
    {
        await using var connection = new NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        return (string)(await command.ExecuteScalarAsync(Cancel))!;
    }

    private async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(await ConnectionString());
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync(Cancel))!;
    }

    /// <summary>Until that many sessions of the database wait for a lock.</summary>
    private async Task WaitForLocks(int expected)
    {
        for (var i = 0; i < 200 && await Scalar("select count(*) from pg_stat_activity where datname = current_database() and wait_event_type = 'Lock'") < expected; i++)
        {
            await Task.Delay(50, Cancel);
        }
    }

    private static void Allow(string folder) => SetMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

    private static void SetMode(string folder, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, mode);
        }
    }

    private int Files() => Directory.GetFiles(_volume, "*", SearchOption.AllDirectories).Length;

    private void AssertFiles(int expected) => Assert.Equal(expected, Files());

    private void AssertNothingStored() => AssertFiles(0);

    /// <summary>The server works on its side of the connection: what it does there is not over when the phone knows.</summary>
    private async Task WaitForFiles(int expected)
    {
        for (var i = 0; i < 300 && Files() != expected; i++)
        {
            await Task.Delay(100, Cancel);
        }

        AssertFiles(expected);
    }

    /// <summary>An Open Wearables that refuses to delete a user.</summary>
    private sealed class Refusal(Action onDelete) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Delete)
            {
                onDelete();
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private sealed record Listed(Guid Id, DateTimeOffset ReceivedAt, long Size, int Format, string Sha256);

    /// <summary>A body whose announced length may be false or absent, and which may stop on the way, for a while or for good.</summary>
    private sealed class Body(byte[] content, Length length, int repeat = 1, int? breakAt = null, int? pauseAt = null) : HttpContent
    {
        private readonly TaskCompletionSource _paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _resumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Paused => _paused.Task;

        public void Resume() => _resumed.TrySetResult();

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            if ((breakAt ?? pauseAt) is { } at)
            {
                await stream.WriteAsync(content.AsMemory(0, at));
                await stream.FlushAsync();
                if (breakAt is not null)
                {
                    throw new IOException("The network is gone.");
                }

                _paused.TrySetResult();
                await _resumed.Task;
                await stream.WriteAsync(content.AsMemory(at));
                return;
            }

            for (var i = 0; i < repeat; i++)
            {
                await stream.WriteAsync(content);
            }
        }

        protected override bool TryComputeLength(out long computed)
        {
            computed = length == Length.True ? content.Length : 10;
            return length != Length.Absent;
        }
    }
}

// Off by default, even when the rest of /api is on.
public class AppBackupsOffTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres) { Settings = { ["Chalker:Api:Audience"] = "chalker-api" } };

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Without_the_path_every_address_is_404_and_the_reset_works()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));
        var phone = AppBackupsTests.Phone(_app, "a");
        var one = new Uri($"/api/v1/backups/{Guid.CreateVersion7()}", UriKind.Relative);
        Assert.Equal(HttpStatusCode.OK, (await phone.Get("/api/v1/me")).StatusCode);

        await AppApiTests.AssertError(await phone.Get("/api/v1/backups"), HttpStatusCode.NotFound, "not_found");
        await AppApiTests.AssertError(await AppBackupsTests.Send(phone, AppBackupsTests.Bytes(10)), HttpStatusCode.NotFound, "not_found");
        await AppApiTests.AssertError(await phone.GetAsync(one, TestContext.Current.CancellationToken), HttpStatusCode.NotFound, "not_found");
        await AppApiTests.AssertError(await phone.DeleteAsync(one, TestContext.Current.CancellationToken), HttpStatusCode.NotFound, "not_found");

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));
        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), reset.Headers.Location!.ToString(), StringComparison.Ordinal);
    }
}
