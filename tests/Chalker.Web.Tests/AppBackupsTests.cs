using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chalker.Web.Tests.Infrastructure;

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
    public async Task Of_two_uploads_at_the_same_time_the_second_waits_and_the_first_is_whole()
    {
        var (phone, other) = (await Phone("a"), await Phone("b"));
        var content = Bytes(50_000);
        var body = new Body(content, Length.True, pauseAt: 20_000);
        var first = Send(phone, body, "1", Hash(content));
        await body.Paused.WaitAsync(TimeSpan.FromSeconds(30), Cancel);
        await WaitForFiles(1);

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
    public async Task Many_uploads_and_deletions_at_once_leave_one_whole_backup_for_the_day()
    {
        var phone = await Phone("a");
        var answers = await Task.WhenAll(Enumerable.Range(1, 20).Select(i => Send(phone, Bytes(i * 1000))));

        Assert.All(answers, a => Assert.Contains(a.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.TooManyRequests }));
        var backup = Assert.Single(await List(phone));
        var content = await (await phone.Get($"{Backups}/{backup.Id}")).Content.ReadAsByteArrayAsync(Cancel);
        Assert.Equal((backup.Size, backup.Sha256), (content.Length, Hash(content)));
        AssertFiles(1);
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
        var folder = Assert.Single(Directory.GetDirectories(_volume));
        await File.WriteAllBytesAsync(Path.Combine(folder, Guid.CreateVersion7() + ".partial"), Bytes(5), Cancel);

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

        await AppApiTests.AssertError(await late, HttpStatusCode.ServiceUnavailable, "unavailable");
        await AppApiTests.AssertError(await a.Get(Backups), HttpStatusCode.Forbidden, "unknown_athlete");
        AssertFiles(1);
        Assert.Single(Directory.GetDirectories(_volume));
        Assert.Equal(20, Assert.Single(await List(b)).Size);

        await _app.SignIn(browser, StubUser.Member("a"));
        Assert.Empty(await List(a));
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
