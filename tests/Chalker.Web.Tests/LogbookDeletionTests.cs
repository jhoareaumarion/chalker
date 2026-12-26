using System.Globalization;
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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #1141: `switch delete`, which erases for good what the site has of an athlete whose logbook is in the app.
public class LogbookDeletionTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Backups = "/api/v1/backups";
    private const int Rounds = 25;

    private static readonly DateTimeOffset SwitchedAt = new(2027, 1, 12, 18, 21, 0, TimeSpan.Zero);

    private readonly string _volume = Directory.CreateTempSubdirectory("chalker-deletion-").FullName;
    private readonly StubOpenWearables _wearables = new();
    private readonly StubBrands _brands = new();
    private readonly ChalkerFactory _app = new(postgres);
    private Guid _lift;
    private Guid _movement;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Auth:SessionLifetime"] = "400.00:00:00";
        _app.Settings["Chalker:Api:Audience"] = "chalker-api";
        _app.Settings["Chalker:Backups:Path"] = _volume;
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Settings["Chalker:Apps:Withings:ClientId"] = StubBrands.WithingsId;
        _app.Settings["Chalker:Apps:Withings:ClientSecret"] = StubBrands.WithingsSecret;
        _app.Wearables = _wearables;
        _app.Brands = _brands;
        await _app.InitializeAsync();
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 2, 11, 9, 0, 0, TimeSpan.Zero));
        _lift = Guid.Parse((await Query("select id::text from movements where name = 'Back squat'")).Single());
        _movement = Guid.Parse((await Query("select id::text from movements where name = 'Wall ball'")).Single());
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
        _brands.Dispose();
        Directory.Delete(_volume, recursive: true);
        GC.SuppressFinalize(this);
    }

    // The tables are those that the database itself says refer to an athlete. One that the deletion forgets fails here.
    [Fact]
    public async Task Everything_goes_but_the_row_and_nothing_of_another_athlete_moves()
    {
        var (a, b) = await Two();
        var (backup, other) = (await Backup(a), await Backup(b));
        var owned = await Query("""
            select distinct c.relname::text from pg_constraint k join pg_class c on c.oid = k.conrelid
            where k.contype = 'f' and k.confrelid = 'athletes'::regclass order by 1
            """);
        var counts = await Db(db => AthleteRows.Count(db, a.Id, Cancel), a.Id);
        Assert.Equal(owned.Order(StringComparer.Ordinal), counts.Select(c => c.Table));
        Assert.All(counts, c => Assert.True(c.Rows > 0, $"No made-up row in {c.Table}: add it to AppExportTests.Rows, then to AthleteRows.Delete."));
        var before = await Holding(b.Id);
        var movements = await Query("select name from movements order by name");

        var (code, output, error) = await Run("delete", $"{a.Id}", "for-good");

        Assert.Equal((0, ""), (code, error));
        Assert.EndsWith("Deleted. Their row and the backups of their phone stay.", output.Trim(), StringComparison.Ordinal);
        // Their identifier is nowhere else, whatever the table and the column.
        Assert.Equal("athletes", Assert.Single(await Holding(a.Id)).Split(' ')[0]);
        Assert.Equal(before, await Holding(b.Id));
        Assert.Equal(movements, await Query("select name from movements order by name"));
        Assert.Empty(await Query("select name from movements where name = 'Added By a' and created_by_athlete_id is not null"));
        Assert.Equal([a.WearablesUser], DeletedUsers());
        Assert.Equal([backup], (await Listed(a)).Select(x => x.Id));
        Assert.Equal([other], (await Listed(b)).Select(x => x.Id));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.StartsWith("Error ", StringComparison.Ordinal));
    }

    // Every column of the row: a new one fails here until somebody decides whether it stays.
    [Fact]
    public async Task The_row_keeps_who_they_are_and_the_dates_of_the_switch()
    {
        string[] kept =
        [
            "id", "issuer", "subject", "display_name", "joined_at", "last_sign_in_at", "time_zone", "site_revision",
            "switched_at", "switch_backup_id", "deletion_from", "switch_undone_at", "undone_switched_at",
        ];
        var (a, _) = await Two();
        await Backup(a);
        await Query($"""
            update athletes set app_invited_at = now(), app_later_count = 2, app_later_at = now(), read_only_from = '2027-01-01', read_only_seen_on = '2027-01-01',
              switch_undone_at = now(), undone_switched_at = now(), undo_seen_at = now(), site_revision = 12 where id = '{a.Id}'
            """);
        var newcomer = await Someone("newcomer");
        var before = await Columns(a.Id);
        var blank = await Columns(newcomer.Id);
        // Each column has something to lose, or the test would prove nothing.
        Assert.All(before.Where(c => c.Key != "site_deleted_at"), c => Assert.NotEqual(c.Key == "id" ? "" : blank[c.Key] is var v && kept.Contains(c.Key) ? "" : v, c.Value));

        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);

        var after = await Columns(a.Id);
        Assert.StartsWith("2027-02-11T09:00:00", after["site_deleted_at"], StringComparison.Ordinal);
        Assert.All(after.Where(c => c.Key != "site_deleted_at"), c => Assert.Equal((c.Key, kept.Contains(c.Key) ? before[c.Key] : blank[c.Key]), (c.Key, c.Value)));
    }

    [Fact]
    public async Task Without_the_word_it_says_what_would_go_and_changes_nothing()
    {
        var (a, _) = await Two();
        await Backup(a, 321);
        var before = await Digest();

        var (code, output, error) = await Run("delete", $"{a.Id}");

        Assert.Equal((0, ""), (code, error));
        var lines = output.Trim().Split(Environment.NewLine);
        Assert.Contains("body_weights: 3", lines);
        Assert.Contains("movements: 1 (they stay in the catalogue, without their author)", lines);
        Assert.Contains("Open Wearables: their user, with its data", lines);
        Assert.Contains("Relies on the backup received on 2027-02-11 09:00 UTC, 321 bytes, read to the end.", lines);
        Assert.Equal($"Nothing changed. To delete all this: switch delete {a.Id} for-good", lines[^1]);
        // Counts, and nothing of the training.
        Assert.DoesNotContain(" of a", output, StringComparison.Ordinal);
        Assert.Equal(before, await Digest());
        Assert.Empty(_wearables.Requests);
        // The usual words of the other verbs do nothing either.
        foreach (var word in new[] { "yes", "FOR-GOOD", "--for-good", "" })
        {
            Assert.Equal(2, (await Run("delete", $"{a.Id}", word)).Code);
        }

        Assert.Equal(before, await Digest());
    }

    [Theory]
    [InlineData("on the site", "they have not switched")]
    [InlineData("never there", "the site never had a logbook of theirs")]
    [InlineData("deleted", "the site has deleted their logbook already")]
    [InlineData("the day before", "their logbook may be deleted from 2027-02-12 on, not before")]
    [InlineData("no backup", "no whole backup received since their switch is on the volume")]
    [InlineData("backup of before", "no whole backup received since their switch is on the volume")]
    [InlineData("backup of the switch", "no whole backup received since their switch is on the volume")]
    [InlineData("backup erased", "no whole backup received since their switch is on the volume")]
    [InlineData("backup altered", "no whole backup received since their switch is on the volume")]
    [InlineData("backup without its end", "no whole backup received since their switch is on the volume")]
    [InlineData("backup without its header", "their backups cannot be read (EndOfStreamException)")]
    [InlineData("backup of another", "no whole backup received since their switch is on the volume")]
    [InlineData("no volume", "their backups cannot be read (DirectoryNotFoundException)")]
    [InlineData("backups not configured", "the backups are not configured here, so none can be checked")]
    [InlineData("Open Wearables not configured", "they have a user in Open Wearables, which is not configured here: its data would stay")]
    [InlineData("nobody", null)]
    public async Task What_is_not_sure_is_refused_and_changes_nothing(string what, string? why)
    {
        var (a, b) = await Two();
        var overrides = new Dictionary<string, string?>();
        if (what == "backup of before")
        {
            await Backup(a);
            await Set(a, $"switched_at = '{_app.Time.GetUtcNow().AddMilliseconds(1):O}'");
            _app.Time.Advance(TimeSpan.FromHours(1));
        }
        else if (what is "backup of another")
        {
            await Backup(b);
        }
        else if (what != "no backup")
        {
            var backup = await Backup(a);
            var file = Path.Combine(_volume, $"{a.Id}", $"{backup}.backup");
            switch (what)
            {
                case "backup of the switch":
                    // Received « after » the switch by a clock that went back meanwhile.
                    await Set(a, $"switch_backup_id = '{backup}'");
                    break;
                case "backup erased":
                    Assert.Equal(HttpStatusCode.NoContent, (await a.Phone.DeleteAsync(new Uri($"{Backups}/{backup}", UriKind.Relative), Cancel)).StatusCode);
                    break;
                case "backup altered":
                    var bytes = await File.ReadAllBytesAsync(file, Cancel);
                    bytes[^1] ^= 1;
                    await File.WriteAllBytesAsync(file, bytes, Cancel);
                    break;
                case "backup without its end":
                    await File.WriteAllBytesAsync(file, (await File.ReadAllBytesAsync(file, Cancel))[..^1], Cancel);
                    break;
                case "backup without its header":
                    await File.WriteAllBytesAsync(file, [1, 2, 3], Cancel);
                    break;
                case "no volume":
                    overrides["Chalker:Backups:Path"] = Path.Combine(_volume, "absent");
                    break;
                case "backups not configured":
                    overrides["Chalker:Backups:Path"] = "";
                    break;
                case "Open Wearables not configured":
                    overrides["Chalker:Wearables:BaseUrl"] = "";
                    overrides["Chalker:Wearables:ApiKey"] = "";
                    break;
                case "on the site":
                    await Set(a, "switched_at = null, switch_backup_id = null, deletion_from = null");
                    break;
                case "never there":
                    await Set(a, "switch_backup_id = null, deletion_from = null");
                    break;
                case "deleted":
                    await Set(a, "site_deleted_at = now()");
                    break;
                case "the day before":
                    // A minute before midnight in Auckland, where they are: in Paris, that day begins twelve hours later.
                    await Set(a, "deletion_from = '2027-02-12'");
                    _app.Time.SetUtcNow(new DateTimeOffset(2027, 2, 11, 10, 59, 0, TimeSpan.Zero));
                    break;
            }
        }

        var before = await Digest();
        var id = what == "nobody" ? Guid.NewGuid() : a.Id;

        foreach (var args in new string[][] { ["delete", $"{id}"], ["delete", $"{id}", "for-good"] })
        {
            var (code, output, error) = await RunWith(overrides, args);
            Assert.Equal((1, "", why is null ? "No such athlete." : $"Nothing changed: {why}."), (code, output, error.Trim()));
        }

        Assert.Equal(before, await Digest());
        Assert.Empty(_wearables.Requests);

        if (what == "the day before")
        {
            _app.Time.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);
        }
    }

    // One table after the other, down to the row itself: a failure gives everything back.
    [Theory]
    [InlineData("rep_max_records", "delete")]
    [InlineData("workouts", "delete")]
    [InlineData("part_movement_quantities", "delete")]
    [InlineData("wearable_records", "delete")]
    [InlineData("auth_sessions", "delete")]
    [InlineData("movements", "update")]
    [InlineData("athletes", "update of site_deleted_at")]
    public async Task A_failure_in_the_middle_leaves_everything(string table, string when)
    {
        var (a, _) = await Two();
        await Backup(a);
        await Query($"""
            create function fails() returns trigger language plpgsql as $$ begin raise exception 'made-up failure'; end $$;
            create trigger zz_fails after {when} on {table} for each row execute function fails()
            """);
        var before = await Digest();

        var (code, _, error) = await Run("delete", $"{a.Id}", "for-good");

        Assert.Equal(1, code);
        Assert.StartsWith("Nothing changed: ", error, StringComparison.Ordinal);
        Assert.Equal(before, await Digest());
        Assert.Empty(_wearables.Requests);

        await Query($"drop trigger zz_fails on {table}");
        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);
        Assert.Single(await Holding(a.Id));
    }

    // As a table that nobody added to the deletion.
    [Fact]
    public async Task A_table_that_keeps_rows_stops_everything()
    {
        var (a, _) = await Two();
        await Backup(a);
        await Query("""
            create function stays() returns trigger language plpgsql as $$ begin return null; end $$;
            create trigger zz_stays before delete on nights for each row execute function stays()
            """);
        var before = await Digest();

        var (code, _, error) = await Run("delete", $"{a.Id}", "for-good");

        Assert.Equal((1, "Nothing changed: rows would be left in nights."), (code, error.Trim()));
        Assert.Equal(before, await Digest());
        Assert.Empty(_wearables.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task When_Open_Wearables_does_not_answer_nothing_goes(bool refuses)
    {
        var (a, _) = await Two();
        await Backup(a);
        _wearables.Faults["DELETE /api/v1/users/"] = refuses ? () => new HttpResponseMessage(HttpStatusCode.InternalServerError) : StubOpenWearables.Throw;
        var before = await Digest();

        var (code, _, error) = await Run("delete", $"{a.Id}", "for-good");

        Assert.Equal((1, "Nothing changed: Open Wearables did not delete their user. Try again later."), (code, error.Trim()));
        Assert.Equal(before, await Digest());

        _wearables.Faults.Clear();
        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);
        Assert.Single(await Holding(a.Id));
    }

    // Open Wearables has deleted, and the database fails at the very end: the second run finishes.
    [Fact]
    public async Task A_second_run_finishes_what_a_failed_commit_left()
    {
        var (a, _) = await Two();
        await Backup(a);
        await Query("""
            create function fails() returns trigger language plpgsql as $$ begin raise exception 'made-up failure'; end $$;
            create constraint trigger zz_fails after update of site_deleted_at on athletes deferrable initially deferred for each row execute function fails()
            """);
        var before = await Digest();

        var (code, output, error) = await Run("delete", $"{a.Id}", "for-good");

        Assert.Equal(1, code);
        Assert.StartsWith("The end is not confirmed: ", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing changed", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Deleted.", output, StringComparison.Ordinal);
        Assert.Equal([a.WearablesUser], DeletedUsers());
        Assert.Equal(before, await Digest());

        await Query("drop trigger zz_fails on athletes");
        // What Open Wearables answers for a user that is not there any more.
        _wearables.Faults["DELETE /api/v1/users/"] = () => new HttpResponseMessage(HttpStatusCode.NotFound);
        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);
        Assert.Single(await Holding(a.Id));
        Assert.Equal([a.WearablesUser, a.WearablesUser], DeletedUsers());
    }

    [Fact]
    public async Task Afterwards_the_phone_goes_on_and_the_site_is_one_page()
    {
        var (a, _) = await Two();
        var backup = await Backup(a);
        var old = await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        Assert.Equal(HttpStatusCode.OK, (await old.Get("/prs")).StatusCode);
        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);

        var site = (await Json(await a.Phone.Get("/api/v1/me"))).GetProperty("site");
        Assert.Equal("deleted", site.GetProperty("state").GetString());
        Assert.Equal(SwitchedAt, site.GetProperty("switchedAt").GetDateTimeOffset());
        Assert.Equal(_app.Time.GetUtcNow(), site.GetProperty("deletedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, site.GetProperty("deletionFrom").ValueKind);
        Assert.Equal(0, site.GetProperty("connectedApps").GetArrayLength());
        await AppApiTests.AssertError(await a.Phone.Get("/api/v1/export"), HttpStatusCode.Gone, "no_site_logbook");
        Assert.Equal(0, (await Json(await a.Phone.Get("/api/v1/export/wearable-records"))).GetProperty("wearableRecords").GetArrayLength());

        // The mark of a reset that did not happen, as old as it takes to be looked at: it goes, not the backups.
        var mark = Path.Combine(_volume, $"{a.Id}.reset");
        await File.WriteAllBytesAsync(mark, [], Cancel);
        File.SetLastWriteTimeUtc(mark, _app.Time.GetUtcNow().UtcDateTime.AddDays(-3));
        _app.Time.Advance(TimeSpan.FromDays(1));
        var next = await Backup(a);
        Assert.False(File.Exists(mark));
        Assert.Equal([next, backup], (await Listed(a)).Select(x => x.Id));
        Assert.Equal(HttpStatusCode.OK, (await a.Phone.Get($"{Backups}/{backup}")).StatusCode);
        var renewal = await a.Phone.PostAsJsonAsync(new Uri("/api/v1/apps/withings/renewal", UriKind.Relative), new { renewalToken = "made-up-renewal" }, Cancel);
        Assert.Equal(StubBrands.AccessToken, (await Json(renewal)).GetProperty("accessToken").GetString());
        var asked = await a.Phone.PostAsJsonAsync(new Uri("/api/v1/switch", UriKind.Relative), new { copy = "made up", backup = next }, Cancel);
        await AppApiTests.AssertError(asked, HttpStatusCode.Conflict, "already_switched");
        Assert.Equal("deleted", (await Json(await a.Phone.PostAsJsonAsync(new Uri("/api/v1/athlete", UriKind.Relative), new { }, Cancel))).GetProperty("site").GetProperty("state").GetString());

        // Signed out everywhere, and signed in again on the page that says where the logbook is.
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), (await old.Get("/")).Headers.Location!.ToString(), StringComparison.Ordinal);
        var browser = await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        foreach (var path in new[] { "/", "/prs", "/sessions", "/profile", "/skills", "/profile/reset" })
        {
            Assert.Equal(ReadOnlySite.GonePath, (await browser.Get(path)).Headers.Location?.OriginalString);
        }

        var page = await (await browser.Get(ReadOnlySite.GonePath)).ReadHtml();
        Assert.Contains("Ton carnet n’est plus ici", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("yes", page.Body!.GetAttribute("data-gone"));

        // Nothing brings the logbook back, nor erases the backups.
        Assert.Equal(1, (await Run("undo", $"{a.Id}")).Code);
        var token = page.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await browser.Post("/profile/reset", token, ("Word", "EFFACER"))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await browser.Post("/prs/new", token, ("Lift", $"{_lift}"), ("Reps", "1"), ("Load", "100"), ("Date", "2027-01-12"))).StatusCode);
        Assert.Equal(2, (await Listed(a)).Count);
        Assert.Equal(["athletes", "auth_sessions"], (await Holding(a.Id)).Select(r => r.Split(' ')[0]).Distinct());
    }

    // A reading that began before the switch and waits for Open Wearables: it stops for them alone.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reading_under_way_brings_nothing_back_and_goes_on_for_the_others(bool watches)
    {
        var (a, b) = (await Someone("a"), await Someone("b"));
        await Backup(a);
        await Connect(a);
        await Connect(b);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _wearables.Delay = () => gate.Task;
        var reading = Read(watches);
        await Until(() => _wearables.Requests.Count > 0);
        // The athletes to read are known, and the first answer waited for.
        _wearables.Delay = null;
        await Switched(a);

        var deleted = await Run("delete", $"{a.Id}", "for-good");
        gate.SetResult();
        await reading;

        Assert.Equal((0, ""), (deleted.Code, deleted.Error));
        Assert.Single(await Holding(a.Id));
        Assert.Contains(await Holding(b.Id), r => r.StartsWith(watches ? "wearable_records " : "body_weights ", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.StartsWith("Error ", StringComparison.Ordinal) || l.StartsWith("Warning Chalker.", StringComparison.Ordinal));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("stopped for athlete", StringComparison.Ordinal));
    }

    // What is written on the row itself goes round the save: the history asked of Withings, a connection first seen on Profil.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task What_is_noted_on_the_row_does_not_come_back_either(bool profile)
    {
        var a = await Someone("a");
        await Backup(a);
        await Set(a, "withings_connected_at = now()");
        var browser = await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        _wearables.PolarConnections[a.WearablesUser] = ("active", null);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _wearables.Delay = () => gate.Task;
        var work = profile ? Task.Run(() => browser.Get("/profile"), Cancel) : Read(watches: false);
        await Until(() => _wearables.Requests.Count > 0);
        _wearables.Delay = null;
        await Switched(a);
        Assert.Equal(0, (await Run("delete", $"{a.Id}", "for-good")).Code);
        _wearables.PolarConnections[a.WearablesUser] = ("active", null);

        gate.SetResult();
        await work;

        var row = await Columns(a.Id);
        Assert.Equal(("", "", ""), (row["polar_connected_at"], row["withings_connected_at"], row["withings_history_asked_at"]));
    }

    // What the site receives between the copy and the switch is not a change of the athlete: the switch is not refused.
    [Fact]
    public async Task A_reading_holds_the_row_and_does_not_count()
    {
        var a = await Someone("a");
        await Connect(a);
        await Query($"update athletes set site_revision = 7 where id = '{a.Id}'");
        var copy = (await Json(await a.Phone.Get("/api/v1/export"))).GetProperty("copy").GetString();

        await Read(watches: true);
        await Read(watches: false);

        var counts = await Db(db => AthleteRows.Count(db, a.Id, Cancel), a.Id);
        Assert.All(counts.Where(c => c.Table is "wearable_records" or "workouts" or "nights" or "body_weights"), c => Assert.True(c.Rows > 0, c.Table));
        Assert.Equal("7", (await Query($"select site_revision::text from athletes where id = '{a.Id}'")).Single());
        var answer = await a.Phone.PostAsJsonAsync(new Uri("/api/v1/switch", UriKind.Relative), new { copy, backup = await Backup(a) }, Cancel);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    }

    // #1339, first point. The reading corrects two weigh-ins in one save, in the order of their identifiers; the reset deletes
    // them in the order they lie in. Without the row of the athlete held first, each waits for the other.
    [Fact]
    public async Task A_reading_of_several_rows_and_a_reset_never_wait_for_each_other_in_a_circle()
    {
        await Query("""
            create function slow() returns trigger language plpgsql as $$ begin perform pg_sleep(0.05); return null; end $$;
            create trigger zz_slow after update on body_weights for each row execute function slow()
            """);
        for (var round = 0; round < Rounds; round++)
        {
            var a = await Someone($"reset-{round}");
            var browser = await _app.SignedInBrowser(StubUser.Member(a.Subject));
            var token = await browser.AntiforgeryToken("/profile");
            var at = _app.Time.GetUtcNow().AddDays(-3);
            await Query($"update athletes set withings_connected_at = now() where id = '{a.Id}'");
            for (var n = 5; n > 0; n--)
            {
                await Query($"""
                    insert into body_weights (id, athlete_id, weight_kg, source, source_at, measured_on, measured_at, created_at, updated_at)
                    values ('01900000-0000-7000-8000-{round * 10 + n:x12}', '{a.Id}', 70, 'withings', '{at.AddHours(n):O}', '2027-02-08', '07:00', now(), now())
                    """);
                _wearables.WeighIn(a.WearablesUser, at.AddHours(n), 71);
            }

            var reading = Read(watches: false);
            await Task.Delay(Random.Shared.Next(0, 80), Cancel);
            var reset = await browser.Post("/profile/reset", token, ("Word", "EFFACER"));
            await reading;

            Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
            Assert.Empty(await Holding(a.Id));
        }

        await NoDeadlock();
        Assert.DoesNotContain(_app.Logs.Lines, l => l.StartsWith("Error ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Against_an_undo_one_of_the_two_wins()
    {
        await Race("undo", async a =>
        {
            var before = (await Holding(a.Id)).Count;
            var (deleted, undone) = await Both(Delete(a), () => Run("undo", $"{a.Id}"));

            Assert.Equal(1, deleted.Code + undone.Code);
            Assert.Equal(deleted.Code == 0 ? "Nothing changed: the site has deleted their logbook." : "", undone.Error.Trim());
            Assert.Equal(deleted.Code == 0 ? "" : "Nothing changed: they have not switched.", deleted.Error.Trim());
            Assert.Equal(deleted.Code == 0 ? 1 : before, (await Holding(a.Id)).Count);
            Assert.Equal(deleted.Code == 0, DeletedUsers().Contains(a.WearablesUser));
            return deleted.Code == 0;
        });
    }

    // The rotation removes the backup that the deletion relies on once the new one is there, never before.
    [Fact]
    public async Task Against_a_backup_that_takes_the_place_of_the_former_both_are_done()
    {
        await Race("upload", async a =>
        {
            var (deleted, sent) = await Both(Delete(a), () => Backup(a, 20));

            Assert.Equal((0, ""), (deleted.Code, deleted.Error));
            Assert.Single(await Holding(a.Id));
            Assert.Equal([sent], (await Listed(a)).Select(x => x.Id));
            return true;
        });
    }

    // Their only backup since the switch, erased from the phone at that moment.
    [Fact]
    public async Task Against_the_erasing_of_the_last_backup_nothing_goes_without_one()
    {
        await Race("erasing", async a =>
        {
            var before = (await Holding(a.Id)).Count;
            var backup = Assert.Single(await Listed(a)).Id;
            var (deleted, erased) = await Both(Delete(a), () => a.Phone.DeleteAsync(new Uri($"{Backups}/{backup}", UriKind.Relative), Cancel));

            Assert.Equal(HttpStatusCode.NoContent, erased.StatusCode);
            Assert.Equal(deleted.Code == 0 ? "" : "Nothing changed: no whole backup received since their switch is on the volume.", deleted.Error.Trim());
            Assert.Equal(deleted.Code == 0 ? 1 : before, (await Holding(a.Id)).Count);
            return deleted.Code == 0;
        });
    }

    [Fact]
    public async Task Against_a_second_deletion_one_is_done()
    {
        await Race("twice", async a =>
        {
            var (first, second) = await Both(Delete(a), () => Delete(a));

            Assert.Equal(1, first.Code + second.Code);
            Assert.Equal("Nothing changed: the site has deleted their logbook already.", (first.Error + second.Error).Trim());
            Assert.Single(await Holding(a.Id));
            Assert.Single(DeletedUsers(), a.WearablesUser);
            return first.Code == 0;
        });
    }

    // The readings know their athletes before the switch, and write at any moment of the deletion.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Against_a_reading_nothing_is_left_nor_comes_back(bool watches)
    {
        await Race($"reading-{watches}", async a =>
        {
            await Query($"update athletes set switched_at = null, switch_backup_id = null, deletion_from = null where id = '{a.Id}'");
            await Connect(a);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _wearables.Clear();
            _wearables.Delay = () => gate.Task;
            var reading = Read(watches);
            await Until(() => _wearables.Requests.Count > 0);
            _wearables.Delay = null;
            await Switched(a);

            var (deleted, _) = await Both(Delete(a), async () =>
            {
                gate.SetResult();
                await reading;
                return true;
            });

            Assert.Equal((0, ""), (deleted.Code, deleted.Error));
            Assert.Single(await Holding(a.Id));
            return true;
        });
    }

    /// <summary>Many times the same meeting, each with an athlete of its own, shifted a little. No error in the logs, and no circle.</summary>
    private async Task Race(string name, Func<Person, Task<bool>> round)
    {
        var deletions = 0;
        for (var i = 0; i < Rounds; i++)
        {
            var a = await Someone($"{name}-{i}");
            await Fill(a, a);
            await Switched(a);
            await Backup(a);
            deletions += await round(a) ? 1 : 0;
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"{name}: the deletion came first or was alone {deletions} times out of {Rounds}");
        await NoDeadlock();
        Assert.DoesNotContain(_app.Logs.Lines, l => l.StartsWith("Error ", StringComparison.Ordinal));
    }

    /// <summary>Both at once, one of them a few milliseconds late: either may win.</summary>
    private static async Task<(T, TOther)> Both<T, TOther>(Task<T> first, Func<Task<TOther>> other)
    {
        var second = Task.Run(
            async () =>
            {
                await Task.Delay(Random.Shared.Next(0, 20), Cancel);
                return await other();
            },
            Cancel);
        await Task.WhenAll(first, second);
        return (await first, await second);
    }

    private Task<(int Code, string Output, string Error)> Delete(Person a) => Task.Run(
        async () =>
        {
            await Task.Delay(Random.Shared.Next(0, 12), Cancel);
            return await Run("delete", $"{a.Id}", "for-good");
        },
        Cancel);

    private async Task<(Person A, Person B)> Two()
    {
        var (a, b) = (await Someone("a"), await Someone("b"));
        await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        await _app.SignedInBrowser(StubUser.Member("b", "Athlete b"));
        await Fill(a, b);
        await Fill(b, a);
        await Switched(a);
        await Switched(b);
        return (a, b);
    }

    /// <summary>An athlete of the site, with a phone and an identifier in Open Wearables, and a movement of their own.</summary>
    private async Task<Person> Someone(string subject)
    {
        var (id, user, added) = (Guid.CreateVersion7(), Guid.NewGuid(), Guid.NewGuid());
        await Query($"""
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at, shows_weight_with_prs{(subject == "newcomer" ? "" : ", wearables_user_id")})
            values ('{id}', '{StubIdentityProvider.Issuer}', '{subject}', 'Athlete {subject}', '2026-01-01', '2026-01-01', true{(subject == "newcomer" ? "" : $", '{user}'")});
            insert into movements (id, name, name_key, is_lift, created_by_athlete_id, created_at)
            values ('{added}', 'Added By {subject}', 'added by {subject}', false, '{id}', now())
            """);
        return new(id, subject, AppBackupsTests.Phone(_app, subject), user, added);
    }

    private Task Fill(Person me, Person other) =>
        Query(AppExportTests.Rows(me.Subject, ForExport(me), ForExport(other)));

    private AppExportTests.Person ForExport(Person p) => new(p.Id, p.Phone, p.WearablesUser, p.Added, _lift, _movement);

    private Task Switched(Person a) => Set(a, $"switched_at = '{SwitchedAt:O}', switch_backup_id = '01900000-0000-7000-8000-000000000001', deletion_from = '2027-02-11'");

    private Task Set(Person a, string columns) => Query($"update athletes set {columns} where id = '{a.Id}'");

    /// <summary>Withings and Polar connected, each with something new to read.</summary>
    private async Task Connect(Person a)
    {
        await Set(a, "withings_connected_at = now(), polar_connected_at = now(), withings_history_asked_at = null, withings_history_read_at = null");
        var now = _app.Time.GetUtcNow();
        for (var n = 1; n < 5; n++)
        {
            _wearables.WeighIn(a.WearablesUser, now.AddDays(-n), 70 + n);
        }

        _wearables.PolarExercise(a.WearablesUser, $"New{a.Subject}", now.AddDays(-2));
        _wearables.PolarNight(a.WearablesUser, now.AddDays(-1).AddHours(-10), now.AddDays(-1).AddHours(-2));
    }

    private Task Read(bool watches) => watches
        ? Task.Run(() => _app.Services.GetRequiredService<WatchArchive>().ReadAll(Cancel), Cancel)
        : Task.Run(() => _app.Services.GetRequiredService<WithingsSync>().ReadAll(Cancel), Cancel);

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 1000 && !done(); i++)
        {
            await Task.Delay(5, Cancel);
        }

        Assert.True(done(), "Nothing was on its way.");
    }

    private List<Guid> DeletedUsers() =>
        [.. _wearables.Requests.Where(r => r.Method == HttpMethod.Delete).Select(r => Guid.Parse(r.PathAndQuery["/api/v1/users/".Length..]))];

    private static async Task<Guid> Backup(Person a, int size = 10)
    {
        var content = RandomNumberGenerator.GetBytes(size);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Backups, UriKind.Relative)) { Content = new ByteArrayContent(content) };
        request.Headers.Add("Chalker-Backup-Format", "1");
        request.Headers.Add("Chalker-Backup-Sha256", Convert.ToHexStringLower(SHA256.HashData(content)));
        var sent = await a.Phone.SendAsync(request, Cancel);
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        return (await Json(sent)).GetProperty("id").GetGuid();
    }

    private static async Task<List<(Guid Id, long Size)>> Listed(Person a) =>
        [.. (await Json(await a.Phone.Get(Backups))).GetProperty("backups").EnumerateArray().Select(b => (b.GetProperty("id").GetGuid(), b.GetProperty("size").GetInt64()))];

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}");
        return JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel));
    }

    private Task<(int Code, string Output, string Error)> Run(params string[] args) => RunWith([], args);

    private async Task<(int Code, string Output, string Error)> RunWith(Dictionary<string, string?> overrides, params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var config = new ConfigurationBuilder().AddConfiguration(_app.Services.GetRequiredService<IConfiguration>()).AddInMemoryCollection(overrides).Build();
        var code = await SwitchCommand.Run(args, config, _app.Time, output, error, wearables: _wearables);
        return (code, output.ToString(), error.ToString());
    }

    private async Task<Dictionary<string, string?>> Columns(Guid athlete) =>
        (await Query($"select e.key || '=' || coalesce(e.value, '') from athletes a, jsonb_each_text(to_jsonb(a)) e where a.id = '{athlete}'"))
        .Select(c => c.Split('=', 2)).ToDictionary(c => c[0], c => (string?)c[1]);

    /// <summary>Every row of the database that names this athlete anywhere, after the name of its table.</summary>
    private async Task<List<string>> Holding(Guid athlete) => [.. (await Everything()).Where(r => r.Contains($"{athlete}", StringComparison.Ordinal))];

    /// <summary>All that the database holds, and the files of the backups.</summary>
    private async Task<string> Digest() =>
        string.Join('\n', (await Everything()).Concat(Directory.GetFiles(_volume, "*", SearchOption.AllDirectories).Order().Select(f => f + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))))));

    private async Task<List<string>> Everything()
    {
        var tables = await Query("select tablename::text from pg_tables where schemaname = 'public' order by 1");
        return await Query(string.Join(" union all ", tables.Select(t => $"select '{t} ' || x::text from \"{t}\" x")) + " order by 1");
    }

    private async Task NoDeadlock() =>
        Assert.Equal("0", (await Query("select deadlocks::text from pg_stat_database where datname = current_database()")).Single());

    private async Task<T> Db<T>(Func<ChalkerDbContext, Task<T>> work, Guid athlete)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        return await work(db);
    }

    private async Task<List<string>> Query(string sql)
    {
        await using var connection = new NpgsqlConnection(_app.Services.GetRequiredService<ChalkerSettings>().Database.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var rows = new List<string>();
        while (await reader.ReadAsync(Cancel))
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }

    private sealed record Person(Guid Id, string Subject, HttpClient Phone, Guid WearablesUser, Guid Added);
}
