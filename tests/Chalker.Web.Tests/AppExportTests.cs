using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #1089: the server gives an athlete all their rows, and nothing of another's.
public class AppExportTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Audience = "chalker-api";
    private const string Export = "/api/v1/export";
    private const string Records = "/api/v1/export/wearable-records";

    /// <summary>What the export has of each table: where its rows are in the document.</summary>
    private static readonly Dictionary<string, Func<JsonElement, IEnumerable<JsonElement>>> Exported = new()
    {
        ["athletes"] = d => [d.GetProperty("athlete")],
        ["movements"] = d => Rows(d, "movements"),
        ["sessions"] = d => Rows(d, "sessions"),
        ["planned_sets"] = d => Rows(d, "sessions").SelectMany(s => Rows(s, "plannedSets")),
        ["session_parts"] = Parts,
        ["strength_sets"] = d => Parts(d).Where(p => p.GetProperty("type").GetString() == "strength").SelectMany(p => Rows(p, "sets")),
        ["part_movements"] = Lines,
        ["part_movement_quantities"] = d => Lines(d).SelectMany(l => Rows(l, "quantities")),
        ["rep_max_records"] = d => Rows(d, "records"),
        ["pr_attempt_dismissals"] = d => Rows(d, "dismissals"),
        ["skill_achievements"] = d => Rows(d, "achievements"),
        ["body_weights"] = d => Rows(d, "bodyWeights"),
        ["workouts"] = d => Rows(d, "workouts"),
        ["nights"] = d => Rows(d, "nights"),
        // From the parts of the archive, which Everything puts there.
        ["wearable_records"] = d => Rows(d, "archive"),
    };

    /// <summary>The tables that never come out, and why.</summary>
    private static readonly Dictionary<string, string> LeftOut = new()
    {
        ["auth_sessions"] = "sign-ins on the site",
        ["data_protection_keys"] = "keys of the site",
        ["push_subscriptions"] = "the secret addresses of the athlete's browsers",
        ["applied_operations"] = "the outbox of the site",
    };

    /// <summary>The columns that never come out of a table that does; athlete_id and the row's parent are never written either.</summary>
    private static readonly Dictionary<string, string[]> LeftOutColumns = new()
    {
        ["athletes"] =
        [
            "id", "issuer", "subject", "display_name", "joined_at", "last_sign_in_at", "time_zone", "wearables_user_id",
            "withings_connected_at", "withings_history_asked_at", "withings_history_read_at", "polar_connected_at", "garmin_connected_at",
            // The switch to the app: GET /api/v1/me says what the app needs of it (#1139).
            "site_revision", "switched_at", "switch_backup_id", "deletion_from", "site_deleted_at", "switch_undone_at", "undone_switched_at",
            "undo_seen_at", "app_invited_at", "app_later_count", "app_later_at", "read_only_from", "read_only_seen_on",
        ],
        // Said by addedByMe.
        ["movements"] = ["created_by_athlete_id"],
        ["planned_sets"] = ["session_id"],
        ["session_parts"] = ["session_id"],
        ["strength_sets"] = ["part_id"],
        ["part_movements"] = ["part_id"],
        ["part_movement_quantities"] = ["line_id"],
    };

    private readonly ChalkerFactory _app = new(postgres) { Settings = { ["Chalker:Api:Audience"] = Audience } };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public void Every_table_of_the_model_is_exported_or_left_out_on_purpose()
    {
        using var scope = _app.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Model;
        var tables = model.GetEntityTypes().Select(e => e.GetTableName()!).ToHashSet(StringComparer.Ordinal);

        Assert.All(tables, t => Assert.True(
            Exported.ContainsKey(t) != LeftOut.ContainsKey(t),
            $"Table {t} is not in the athlete's export (AppExport.cs). Add its rows and its count there and its path to Exported here, or say in LeftOut why it stays on the site."));
        Assert.Superset(Exported.Keys.Concat(LeftOut.Keys).ToHashSet(StringComparer.Ordinal), tables);
        Assert.Equal(tables.Count, Exported.Count + LeftOut.Count);
    }

    [Fact]
    public async Task Each_athlete_gets_every_one_of_their_rows_with_every_column_and_no_row_of_the_other()
    {
        var (a, b) = await TwoAthletes();

        foreach (var (me, other) in new[] { (a, b), (b, a) })
        {
            var document = await Everything(me);
            foreach (var (table, rowsIn) in Exported)
            {
                var rows = rowsIn(document).ToList();
                var mine = table switch
                {
                    "athletes" => $"id = '{me.Id}'",
                    "movements" => $"id in ('{me.Added}', '{other.Added}', '{me.Lift}', '{me.Movement}')",
                    _ => $"athlete_id = '{me.Id}'",
                };
                var stored = (await Query($"select to_jsonb(t) from {table} t where {mine}")).Select(r => JsonElement.Parse(r)).ToList();

                Assert.NotEmpty(stored);
                Assert.True(stored.Count == rows.Count, $"{table}: {stored.Count} rows in the database, {rows.Count} in the export.");
                if (Has(document.GetProperty("check").GetProperty("counts"), table) is { } count)
                {
                    Assert.Equal(stored.Count, count.GetInt32());
                }
                else
                {
                    Assert.True(table is "athletes" or "movements", $"{table} has no count to check it with.");
                }

                await AssertSame(table, stored, rows, other);
            }
        }
    }

    [Fact]
    public async Task Nothing_of_the_sign_in_the_connections_or_the_other_athlete_comes_out()
    {
        var (a, b) = await TwoAthletes();
        await Query($$$"""
            update wearable_records set data = '{"sleep": {"id": "s", "user_id": "{{{a.WearablesUser}}}", "link": "/users/{{{a.WearablesUser:N}}}/s"}}'
            where athlete_id = '{{{a.Id}}}' and kind = 'night'
            """);

        var text = await Text(await a.Phone.Get(Export + $"?athlete={b.Id}&sub=b")) + await Text(await a.Phone.Get(Records + $"?athlete={b.Id}"));

        Assert.Contains("note of a", text, StringComparison.Ordinal);
        Assert.Contains("user_id", text, StringComparison.Ordinal);
        string[] secrets =
        [
            a.Id.ToString(), "Athlete a", StubIdentityProvider.Issuer, "Pacific/Auckland", "push.example",
            a.WearablesUser.ToString(), a.WearablesUser.ToString("N"),
            b.Id.ToString(), "Athlete b", " of b", b.WearablesUser.ToString(),
        ];
        Assert.All(secrets, s => Assert.DoesNotContain(s, text, StringComparison.OrdinalIgnoreCase));
        // Every identifier of a row of the other, whatever the table.
        foreach (var table in Exported.Keys.Except(["athletes", "movements"]))
        {
            Assert.All(await Query($"select id::text from {table} where athlete_id = '{b.Id}'"), id => Assert.DoesNotContain(id, text, StringComparison.Ordinal));
        }

        // Nor in the log.
        Assert.Contains(_app.Logs.Lines, l => l.Contains("GET /api/v1/export answered 200", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("note of a", StringComparison.Ordinal) || l.Contains("102.5", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_movement_of_another_athlete_says_nothing_of_its_author()
    {
        var (a, b) = await TwoAthletes();

        var movements = Rows(await Json(await a.Phone.Get(Export)), "movements").ToDictionary(m => m.GetProperty("id").GetGuid());

        // Their own although no row uses it, the other's because one does; of the rest of the catalogue, what is used.
        Assert.Equal(new[] { a.Added, b.Added, a.Lift, a.Movement }.Order(), movements.Keys.Order());
        Assert.True(movements[a.Added].GetProperty("addedByMe").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, movements[a.Added].GetProperty("completedAt").ValueKind);
        var others = movements[b.Added];
        Assert.Equal("Added By b", others.GetProperty("name").GetString());
        Assert.Equal("added by b", others.GetProperty("nameKey").GetString());
        Assert.Equal(movements[a.Lift].EnumerateObject().Select(p => p.Name), others.EnumerateObject().Select(p => p.Name));
        Assert.False(others.GetProperty("addedByMe").GetBoolean());
        Assert.All(others.EnumerateObject().Where(p => p.Name.StartsWith("complet", StringComparison.Ordinal)), p => Assert.Equal(JsonValueKind.Null, p.Value.ValueKind));
    }

    [Fact]
    public async Task The_figures_to_check_the_import_are_those_of_the_database()
    {
        var (a, _) = await TwoAthletes();
        await Query($"""
            insert into rep_max_records (id, athlete_id, movement_id, reps, load_kg, performed_on, created_at, updated_at) values
              (gen_random_uuid(), '{a.Id}', '{a.Lift}', 1, 110, '2026-03-01', now(), now()),
              (gen_random_uuid(), '{a.Id}', '{a.Lift}', 1, 110, '2026-02-01', now(), now()),
              (gen_random_uuid(), '{a.Id}', '{a.Lift}', 1, 0.25, '2026-01-01', now(), now())
            """);

        var check = (await Json(await a.Phone.Get(Export))).GetProperty("check");

        var totals = check.GetProperty("totalsKg");
        // 3 x 102.5 + 5 x 100.
        Assert.Equal("807.5", totals.GetProperty("strength_sets").GetString());
        Assert.Equal("22.5", totals.GetProperty("part_movement_quantities").GetString());
        Assert.Equal("60", totals.GetProperty("planned_sets").GetString());
        Assert.Equal("322.75", totals.GetProperty("rep_max_records").GetString());
        Assert.Equal("150.65", totals.GetProperty("body_weights").GetString());

        // The heaviest, and of two alike the earliest.
        Assert.Equal(
            [$"{a.Lift} 1 110 2026-02-01", $"{a.Lift} 3 102.5 2026-01-05"],
            check.GetProperty("prs").EnumerateArray().Select(p => $"{p.GetProperty("movementId")} {p.GetProperty("reps")} {p.GetProperty("loadKg")} {p.GetProperty("performedOn")}"));

        var skills = _app.Services.GetRequiredService<SkillCatalogue>();
        var states = check.GetProperty("skills").EnumerateArray().ToDictionary(s => s.GetProperty("key").GetString()!);
        Assert.Equal(skills.All.Select(s => s.Key), states.Keys);
        Assert.Equal(("firstRep", 1), (states["ring-row"].GetProperty("state").GetString(), states["ring-row"].GetProperty("level").GetInt32()));
        Assert.Contains(states.Values, s => s.GetProperty("state").GetString() == "locked" && s.GetProperty("level").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task An_athlete_with_nothing_gets_a_whole_document()
    {
        await _app.SignedInBrowser(StubUser.Member("a"));

        var document = await Everything(new(default, Phone("a"), default, default, default, default));

        Assert.Equal(1, document.GetProperty("format").GetInt32());
        Assert.Equal("60", document.GetProperty("athlete").GetProperty("defaultBoxCm").GetString());
        Assert.All(Exported.Keys.Except(["athletes"]), t => Assert.Empty(Exported[t](document)));
        Assert.All(document.GetProperty("check").GetProperty("counts").EnumerateObject(), c => Assert.Equal(0, c.Value.GetInt32()));
    }

    [Fact]
    public async Task The_document_is_one_state_of_the_data_although_the_athlete_writes_meanwhile()
    {
        var (a, _) = await TwoAthletes();
        await ManySessions(a);

        // The answer has begun, and waits for the phone: the sessions are not all read yet, and the records not at all.
        using var response = await a.Phone.GetAsync(new Uri(Export, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, Cancel);
        await Query($"""
            insert into rep_max_records (id, athlete_id, movement_id, reps, load_kg, performed_on, created_at, updated_at)
              values (gen_random_uuid(), '{a.Id}', '{a.Lift}', 5, 200, '2026-04-01', now(), now());
            delete from sessions where athlete_id = '{a.Id}' and notes like 'long%'
            """);

        // A second one would take another connection.
        await AppApiTests.AssertError(await a.Phone.Get(Export), HttpStatusCode.TooManyRequests, "busy");

        var before = await Json(response);
        var after = await Json(await a.Phone.Get(Export));
        foreach (var document in new[] { before, after })
        {
            Assert.All(
                document.GetProperty("check").GetProperty("counts").EnumerateObject().Where(c => c.Name != "wearable_records"),
                c => Assert.Equal(c.Value.GetInt32(), Exported[c.Name](document).Count()));
        }

        Assert.Equal(300, Rows(before, "sessions").Count() - Rows(after, "sessions").Count());
        Assert.Equal(1, Rows(after, "records").Count() - Rows(before, "records").Count());
    }

    [Fact]
    public async Task An_export_that_lasts_too_long_is_cut_and_can_be_asked_again()
    {
        var (a, _) = await TwoAthletes();
        await ManySessions(a);

        using (var response = await a.Phone.GetAsync(new Uri(Export, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, Cancel))
        {
            _app.Time.Advance(AppExport.Longest);
            await Assert.ThrowsAnyAsync<Exception>(() => response.Content.ReadAsStringAsync(Cancel));
        }

        Assert.Equal(303, Rows(await Json(await a.Phone.Get(Export)), "sessions").Count());
    }

    [Fact]
    public async Task The_archive_of_the_watches_comes_in_parts()
    {
        var (a, b) = await TwoAthletes();
        await Query($$$"""
            insert into wearable_records (id, athlete_id, provider, kind, source_id, starts_at, fetched_at, data)
            select gen_random_uuid(), '{{{a.Id}}}', 'polar', 'workout', 'long-' || n, now(), now(), jsonb_build_object('n', n, 'samples', repeat('1,', 500000))
            from generate_series(1, 13) n
            """);

        var listed = Rows(await Json(await a.Phone.Get(Export)), "wearableRecords")
            .Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("fetchedAt").GetString())).ToList();
        var parts = await ArchiveOf(a.Phone);

        Assert.Equal(15, listed.Count);
        Assert.True(parts.Count > 2, $"{parts.Count} parts");
        Assert.Equal(listed, parts.SelectMany(p => p).Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("fetchedAt").GetString())));
        Assert.All(parts, p => Assert.InRange(p.Sum(r => r.GetRawText().Length), 1, AppExport.PartBytes + 1_100_000));

        // The place where a part of one athlete starts gives another only their own.
        var ids = Rows(await Json(await b.Phone.Get($"{Records}?after={Guid.Empty}")), "wearableRecords").Select(r => r.GetProperty("id").GetString()!);
        Assert.Equal((await Query($"select id::text from wearable_records where athlete_id = '{b.Id}'")).Order(), ids.Order());
        await AppApiTests.AssertError(await b.Phone.Get(Records + "?after=1' or 1=1"), HttpStatusCode.BadRequest, "bad_request");
    }

    /// <summary>
    /// The app is tested with what the server really answers (#1090): app/tests/site-copy loads these two files in its database.
    /// Once the form of the export has changed, or the skills of the seed, CHALKER_WRITE_EXPORT=1 writes them again.
    /// </summary>
    [Fact]
    public async Task The_files_the_app_is_tested_with_are_what_the_server_answers()
    {
        await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        await _app.SignedInBrowser(StubUser.Member("b", "Athlete b"));
        // The same identifiers at each run, before anything names them.
        await Query("""
            update movements set created_at = '2025-01-01T08:00:00Z';
            update movements set id = '01900000-0000-7000-8000-000000000001' where name = 'Back squat';
            update movements set id = '01900000-0000-7000-8000-000000000002' where name = 'Wall ball';
            update movements set id = '01900000-0000-7000-8000-000000000003' where name = 'Deadlift';
            update movements set id = '01900000-0000-7000-8000-000000000004' where name = 'Pull-up'
            """);
        var (a, b) = (await PersonOf("a", "Back squat", steady: true), await PersonOf("b", "Deadlift", steady: true));
        await Fill("a", a, b, steady: true);
        // What the app has to match: a movement the athlete added before the catalogue had it, and one
        // that the app knows by an alias, each named by a record, and the second by a plan too.
        await Query($"""
            update movements set created_by_athlete_id = '{a.Id}', completed_at = '2026-01-10T08:00:00Z' where name = 'Pull-up';
            insert into movements (id, name, name_key, is_lift, created_by_athlete_id, created_at)
              values ('01900000-0000-7000-8000-000000000005', 'Back squats', 'back squats', true, '{a.Id}', '2026-01-10T08:00:00Z');
            insert into sessions (id, athlete_id, performed_on, performed_at, is_planned, planned_skills, planned_lifts, created_at, updated_at) values
              ('01900000-0000-7000-8000-000000000006', '{a.Id}', '2027-01-02', '18:00', true, array[]::text[], array['01900000-0000-7000-8000-000000000005', '{a.Added}', '{a.Lift}']::uuid[], '2026-01-10T08:00:00Z', '2026-01-10T08:00:00Z');
            insert into rep_max_records (id, athlete_id, movement_id, reps, load_kg, performed_on, created_at, updated_at) values
              ('01900000-0000-7000-8000-000000000007', '{a.Id}', '01900000-0000-7000-8000-000000000004', 1, 20, '2026-01-10', '2026-01-10T08:00:00Z', '2026-01-10T08:00:00Z'),
              ('01900000-0000-7000-8000-000000000008', '{a.Id}', '01900000-0000-7000-8000-000000000005', 3, 60.00, '2026-01-10', '2026-01-10T08:00:01Z', '2026-01-10T08:00:00Z'),
              ('01900000-0000-7000-8000-000000000009', '{a.Id}', '{a.Lift}', 3, 102.5, '2026-01-09', '2026-01-10T08:00:00Z', '2026-01-10T08:00:00Z');
            """);

        var export = await Text(await a.Phone.Get(Export));
        export = Regex.Replace(export, "(?<=\"exportedAt\":\")[^\"]+", "2026-01-10T08:00:00.000Z");
        export = Regex.Replace(export, "(?<=\"copy\":\")[^\"]+", "sealed-by-the-server");
        var archive = await Text(await a.Phone.Get(Records));

        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Chalker.slnx")))
        {
            folder = folder.Parent!;
        }

        foreach (var (name, text) in new[] { ("export.json", export), ("archive.json", archive) })
        {
            var file = Path.Combine(folder.FullName, "app", "tests", "site-copy", "from-the-server", name);
            if (Environment.GetEnvironmentVariable("CHALKER_WRITE_EXPORT") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllTextAsync(file, text, Cancel);
            }

            Assert.True(File.Exists(file) && await File.ReadAllTextAsync(file, Cancel) == text,
                $"app/tests/site-copy/from-the-server/{name} is not what the server answers. Run this test with CHALKER_WRITE_EXPORT=1, then the tests of the app.");
        }
    }

    [Theory]
    [InlineData(Export)]
    [InlineData(Records)]
    public async Task Only_a_token_of_an_athlete_opens_it(string path)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("a"));

        await AppApiTests.AssertError(await browser.Get(path), HttpStatusCode.Unauthorized, "invalid_token");
        await AppApiTests.AssertError(await Phone(new StubUser("a")).Get(path), HttpStatusCode.Forbidden, "not_a_member");
        await AppApiTests.AssertError(await Phone("new").Get(path), HttpStatusCode.Forbidden, "unknown_athlete");
        var response = await Phone("a").Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    private static IEnumerable<JsonElement> Rows(JsonElement parent, string name) => parent.GetProperty(name).EnumerateArray();

    private static IEnumerable<JsonElement> Parts(JsonElement document) => Rows(document, "sessions").SelectMany(s => Rows(s, "parts"));

    private static IEnumerable<JsonElement> Lines(JsonElement document) => Parts(document).SelectMany(p => Rows(p, "movements"));

    private static JsonElement? Has(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? value : null;

    /// <summary>
    /// Compares every column PostgreSQL has with what came out, in the form the app stores. The rows made up fill every
    /// column at least once: a new column fails here until it is exported or left out.
    /// </summary>
    private async Task AssertSame(string table, List<JsonElement> stored, List<JsonElement> rows, Person other)
    {
        var leftOut = LeftOutColumns.GetValueOrDefault(table, []).Append("athlete_id").ToHashSet(StringComparer.Ordinal);
        var types = (await Query($"select column_name || ' ' || data_type from information_schema.columns where table_name = '{table}'"))
            .Select(c => c.Split(' ', 2)).ToDictionary(c => c[0], c => c[1]);
        var byId = table == "athletes" ? null : rows.ToDictionary(r => r.GetProperty("id").GetGuid());
        foreach (var (column, type) in types.Where(t => !leftOut.Contains(t.Key)))
        {
            var name = column == "family_order" ? "skillsetOrder" : Camel(column);
            Assert.True(stored.Any(s => s.GetProperty(column).ValueKind != JsonValueKind.Null), $"No made-up row fills {table}.{column}: add it to Fill.");
            Assert.True(rows.Any(r => Has(r, name) is { ValueKind: not JsonValueKind.Null }), $"{table}.{column} is not in the export (AppExportRows.cs).");
            foreach (var row in stored)
            {
                var actual = byId is null ? rows[0] : byId[row.GetProperty("id").GetGuid()];
                var value = row.GetProperty(column);
                if (Has(actual, name) is not { } written)
                {
                    // Only a part leaves out what its type does not have.
                    Assert.Equal("session_parts", table);
                    Assert.True(value.ValueKind is JsonValueKind.Null or JsonValueKind.False, $"{table}.{column} is missing from a part that has it.");
                }
                else if (!(table == "movements" && row.GetProperty("id").GetGuid() == other.Added && column.StartsWith("complet", StringComparison.Ordinal)))
                {
                    var expected = column == "unit" ? Unit(value) : Expected(type, value);
                    Assert.True(JsonElement.DeepEquals(expected, type == "jsonb" ? JsonElement.Parse(written.GetString()!) : written), $"{table}.{column}: {expected} expected, {written} written.");
                }
            }
        }

        var known = types.Keys.Select(c => c == "family_order" ? "skillsetOrder" : Camel(c)).ToHashSet(StringComparer.Ordinal);
        Assert.All(rows.SelectMany(r => r.EnumerateObject()).Select(p => p.Name).Distinct(), name =>
            Assert.True(known.Contains(name) || name is "addedByMe" or "plannedSets" or "parts" or "sets" or "movements" or "quantities", $"{table}: {name} is no column."));
    }

    /// <summary>A value of PostgreSQL in the form of the app (docs/reference/data-model.md).</summary>
    private static JsonElement Expected(string type, JsonElement value) => value.ValueKind == JsonValueKind.Null ? value : type switch
    {
        // The division takes the zeros at the end away.
        "numeric" => JsonSerializer.SerializeToElement((value.GetDecimal() / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture)),
        "timestamp with time zone" => JsonSerializer.SerializeToElement(
            DateTimeOffset.FromUnixTimeMilliseconds(value.GetDateTimeOffset().ToUnixTimeMilliseconds()).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)),
        "time without time zone" => JsonSerializer.SerializeToElement(value.GetString()![..8]),
        _ => value,
    };

    /// <summary>The one code that the types of the app write otherwise than the database: QuantityUnit in quantity.ts.</summary>
    private static JsonElement Unit(JsonElement code) =>
        JsonSerializer.SerializeToElement(code.GetString() switch { "cal/h" => "calPerHour", "s" => "second", "min" => "minute", var same => same });

    private static string Camel(string column)
    {
        var words = column.Split('_');
        return words[0] + string.Concat(words.Skip(1).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    internal sealed record Person(Guid Id, HttpClient Phone, Guid WearablesUser, Guid Added, Guid Lift, Guid Movement);

    private HttpClient Phone(string subject) => Phone(StubUser.Member(subject));

    private HttpClient Phone(StubUser user)
    {
        var phone = _app.CreateBrowser();
        phone.DefaultRequestHeaders.Authorization = new("Bearer", _app.Idp.AccessToken(user, Audience));
        return phone;
    }

    private static async Task<string> Text(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Cancel);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) => JsonElement.Parse(await Text(response));

    /// <summary>Each part of the archive, from the first to the one without a next.</summary>
    private static async Task<List<List<JsonElement>>> ArchiveOf(HttpClient phone)
    {
        var parts = new List<List<JsonElement>>();
        for (string? next = ""; next is not null;)
        {
            var part = await Json(await phone.Get(Records + (next.Length == 0 ? "" : "?after=" + next)));
            parts.Add([.. Rows(part, "wearableRecords")]);
            next = part.GetProperty("next").GetString();
        }

        return parts;
    }

    /// <summary>The document with, under "archive", the records of the watches as their parts bring them.</summary>
    private static async Task<JsonElement> Everything(Person person)
    {
        var document = await Text(await person.Phone.Get(Export));
        var archive = (await ArchiveOf(person.Phone)).SelectMany(p => p).Select(r => r.GetRawText());
        return JsonElement.Parse(document[..^1] + ",\"archive\":[" + string.Join(',', archive) + "]}");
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

    /// <summary>300 sessions of 4 kB: more than what waits between the server and a phone that does not read.</summary>
    private Task ManySessions(Person person) => Query($"""
        insert into sessions (id, athlete_id, performed_on, performed_at, notes, is_planned, planned_skills, planned_lifts, created_at, updated_at)
        select gen_random_uuid(), '{person.Id}', date '2025-01-01' + n, '18:00', rpad('long', 2000, 'é'), false, array[]::text[], array[]::uuid[], now(), now()
        from generate_series(1, 300) n
        """);

    private async Task<(Person A, Person B)> TwoAthletes()
    {
        await _app.SignedInBrowser(StubUser.Member("a", "Athlete a"));
        await _app.SignedInBrowser(StubUser.Member("b", "Athlete b"));
        var (a, b) = (await PersonOf("a", "Back squat"), await PersonOf("b", "Deadlift"));
        await Fill("a", a, b);
        await Fill("b", b, a);
        return (a, b);
    }

    private async Task<Person> PersonOf(string subject, string lift, bool steady = false)
    {
        var id = Guid.Parse(Assert.Single(await Query($"select id::text from athletes where subject = '{subject}'")));
        var added = steady ? Guid.Parse($"01900000-0000-7000-8000-00000000000{subject}") : Guid.CreateVersion7();
        await Query(Steady(steady, $"""
            insert into movements (id, name, name_key, is_lift, created_by_athlete_id, created_at, completed_at, completion_notified_at, completion_seen_at)
            values ('{added}', 'Added By {subject}', 'added by {subject}', false, '{id}', now(), now(), now(), now())
            """));
        return new(id, Phone(subject), Guid.NewGuid(), added, await Seeded(lift), await Seeded("Wall ball"));

        async Task<Guid> Seeded(string name) => Guid.Parse(Assert.Single(await Query($"select id::text from movements where name = '{name}'")));
    }

    /// <summary>Statements whose identifiers and times are the same at each run, when asked.</summary>
    private static string Steady(bool steady, string sql)
    {
        var made = 0;
        return steady
            ? Regex.Replace(sql, @"gen_random_uuid\(\)", _ => $"'01900000-0000-7000-9000-{++made:x12}'")
                .Replace("now()", "timestamptz '2026-01-10T08:00:00Z'", StringComparison.Ordinal)
            : sql;
    }

    /// <summary>Made-up rows that fill every column of every table at least once. The text of each says whose it is.</summary>
    private Task Fill(string name, Person me, Person other, bool steady = false) => Query(Rows(name, me, other, steady));

    /// <summary>The same rows for the deletion (#1141).</summary>
    internal static string Rows(string name, Person me, Person other, bool steady = false)
    {
        var ids = Enumerable.Range(1, 5).Select(n => steady ? Guid.Parse($"01900000-0000-7000-a000-{n:x12}") : Guid.NewGuid()).ToArray();
        var (done, plan, strength, wod, line) = (ids[0], ids[1], ids[2], ids[3], ids[4]);
        return Steady(steady, $$"""
            update athletes set time_zone = 'Pacific/Auckland', family_order = array['legs', 'core'], default_box_cm = 75, default_dumbbell_kg = 22.5,
              default_kettlebell_kg = 16, countdown_seconds = 5, part_rest_seconds = 180, weekly_target = 4, bar_kg = 15, sex = 'women', height_cm = 171,
              shows_weight_with_prs = false, polar_sensor = 'chest', garmin_sensor = 'wrist', wearables_user_id = '{{me.WearablesUser}}',
              withings_connected_at = now(), withings_history_asked_at = now(), withings_history_read_at = now(), polar_connected_at = now(), garmin_connected_at = now()
              where id = '{{me.Id}}';

            insert into sessions (id, athlete_id, performed_on, performed_at, notes, rpe, duration_seconds, duration_source, is_planned, planned_skills, area_key, planned_lifts, reminded_before_at, reminded_after_at, created_at, updated_at) values
              ('{{done}}', '{{me.Id}}', '2026-01-05', '18:30:15', E'note of {{name}}: "é" <b>\n', 7, 3600, 'run', false, array[]::text[], null, array[]::uuid[], null, null, '2026-01-05T17:00:00.123987Z', '2026-01-05T18:00:00Z'),
              ('{{plan}}', '{{me.Id}}', '2026-12-31', '07:00', null, null, null, null, true, array['pull-up'], 'mvp-mezzanine', array['{{me.Lift}}']::uuid[], now(), now(), now(), now()),
              (gen_random_uuid(), '{{me.Id}}', '2026-01-06', '00:00', null, null, 60, 'typed', false, array[]::text[], null, array[]::uuid[], null, null, now(), now());

            insert into planned_sets (id, athlete_id, session_id, position, movement_id, reps, load_kg, pair, seconds, held_seconds, is_warmup) values
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 0, '{{me.Lift}}', 5, 60, true, null, null, true),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 1, '{{me.Movement}}', null, null, false, 45, 40, false);

            insert into session_parts (id, athlete_id, session_id, position, type, description, source_kind, source_text, times, block_rounds, is_warmup, benchmark_key, benchmark_version,
              rest_seconds, duration_seconds, rounds, extra_reps, last_round_reps, time_cap_seconds, outcome, time_seconds, reps_missing, reps_at_cap, interval_seconds, interval_count, total_reps, cap_seconds, first_pr_search, note) values
              ('{{strength}}', '{{me.Id}}', '{{done}}', 0, 'strength', null, 'manual', null, 1, null, true, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, 1200, true, 'cue of {{name}}'),
              ('{{wod}}', '{{me.Id}}', '{{done}}', 1, 'amrap', 'text of {{name}}', 'image', 'board of {{name}}', 1, array[3, 2]::smallint[], false, 'cindy', 'scaled', null, 720, 5, 12, array[5, 7], null, null, null, null, null, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 2, 'for_time', 'text', 'manual', null, 1, null, false, null, null, null, null, null, null, null, 900, 'finished', 850, null, null, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 3, 'for_time', 'text', 'manual', null, 1, null, false, null, null, null, null, null, null, null, 900, 'capped', null, 15, null, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 4, 'for_time', 'text', 'manual', null, 1, null, false, null, null, null, null, null, null, null, 900, 'capped', null, null, 143, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 5, 'emom', 'text', 'manual', null, 1, null, false, null, null, null, null, null, null, null, null, null, null, null, null, 60, 12, 113, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 6, 'rest', null, 'manual', null, 1, null, false, null, null, 120, null, null, null, null, null, null, null, null, null, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 7, 'accessory', 'text', 'manual', null, 4, null, true, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, false, null),
              (gen_random_uuid(), '{{me.Id}}', '{{done}}', 8, 'free_form', 'text', 'manual', null, 1, null, false, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, false, null);

            insert into strength_sets (id, athlete_id, part_id, position, movement_id, reps, load_kg, is_warmup, pr_declined, failed, reps_in_reserve, prescribed_percent) values
              (gen_random_uuid(), '{{me.Id}}', '{{strength}}', 0, '{{me.Lift}}', 3, 102.5, true, true, true, 2, 85),
              (gen_random_uuid(), '{{me.Id}}', '{{strength}}', 1, '{{me.Lift}}', 5, 100, false, false, false, null, null);

            insert into part_movements (id, athlete_id, part_id, position, set_position, movement_id, is_warmup, is_buy_in, block, interval_seconds, reps, pr_declined, rest_seconds) values
              ('{{line}}', '{{me.Id}}', '{{wod}}', 0, 0, '{{other.Added}}', true, true, 0, 60, 21, true, null),
              (gen_random_uuid(), '{{me.Id}}', '{{wod}}', 1, 2, '{{me.Movement}}', false, false, 1, null, null, false, 90);

            insert into part_movement_quantities (id, athlete_id, line_id, unit, value, pair) values
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'kg', 22.5, true),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'cal/h', 1234.05, false),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'cal', 15, false),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'm', 400, false),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'cm', 60, false),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 's', 45, false),
              (gen_random_uuid(), '{{me.Id}}', '{{line}}', 'min', 1.5, false);

            insert into rep_max_records (id, athlete_id, movement_id, session_id, reps, load_kg, performed_on, note, notified_at, created_at, updated_at) values
              (gen_random_uuid(), '{{me.Id}}', '{{me.Lift}}', '{{done}}', 3, 102.5, '2026-01-05', 'record of {{name}}', now(), now(), now());
            insert into pr_attempt_dismissals (id, athlete_id, movement_id, reps, estimate_kg, created_at) values
              (gen_random_uuid(), '{{me.Id}}', '{{me.Lift}}', 1, 117.25, now());
            insert into skill_achievements (id, athlete_id, skill_key, level, achieved_on, note, created_at, updated_at) values
              (gen_random_uuid(), '{{me.Id}}', 'ring-row', 1, '2026-01-02', 'skill of {{name}}', now(), now());
            insert into body_weights (id, athlete_id, weight_kg, source, source_at, fat_mass_kg, muscle_mass_kg, measured_on, measured_at, created_at, updated_at) values
              (gen_random_uuid(), '{{me.Id}}', 75.35, 'withings', now(), 12.1, 58, '2026-01-04', '07:02:03.456', now(), now()),
              (gen_random_uuid(), '{{me.Id}}', 75.3, null, null, null, null, '2026-01-05', null, now(), now()),
              (gen_random_uuid(), '{{me.Id}}', null, 'withings', now() - interval '1 day', null, null, '2026-01-03', '07:00', now(), now());

            insert into wearable_records (id, athlete_id, provider, kind, source_id, starts_at, fetched_at, data) values
              (gen_random_uuid(), '{{me.Id}}', 'polar', 'workout', 'same', now(), now(), '{"id": "same", "samples": [{"recording-rate": 1, "data": "101,102"}], "exact": 0.1234567890123456789}'),
              (gen_random_uuid(), '{{me.Id}}', 'garmin', 'night', 'night', now(), now(), '{"sleep": {"id": "night"}, "series": []}');
            insert into workouts (id, athlete_id, provider, source_id, sport, starts_at, ends_at, duration_seconds, average_heart_rate, maximum_heart_rate, distance_meters,
              zone_seconds, zone_lower_limits, zone_upper_limits, heart_rate, heart_rate_source, device, session_id, dismissed_session_id) values
              (gen_random_uuid(), '{{me.Id}}', 'polar', 'same', 'running', now(), now() + interval '1 hour', 3500, 140, 181, 5012,
              array[1, 2, 3, 4, 5], array[90, 108, 126, 144, 162]::smallint[], array[108, 126, 144, 162, 180]::smallint[], array[101, null, 103]::smallint[], 'chest', 'Watch of {{name}}', '{{done}}', '{{plan}}');
            insert into nights (id, athlete_id, provider, wake_date, source_ids, starts_at, ends_at, duration_seconds, mean_rmssd, mean_heart_rate) values
              (gen_random_uuid(), '{{me.Id}}', 'garmin', '2026-01-05', array['night'], now(), now() + interval '8 hours', 28000, 47.333333333333336, 51.2);

            insert into push_subscriptions (id, athlete_id, endpoint, p256dh, auth, created_at) values (gen_random_uuid(), '{{me.Id}}', 'https://push.example/{{name}}', 'k', 'a', now());
            insert into applied_operations (athlete_id, id, applied_at) values ('{{me.Id}}', gen_random_uuid(), now());
            """);
    }
}
