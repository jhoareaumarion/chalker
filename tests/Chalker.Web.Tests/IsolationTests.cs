using System.Net;
using System.Text.RegularExpressions;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// ADR 0005 and #22: per-athlete isolation is structural, and checked by tests.
public class IsolationTests(PostgresServer postgres) : IAsyncLifetime
{
    /// <summary>Tables every athlete shares. Any other table must carry the Ownership query filter.</summary>
    private static readonly HashSet<string> SharedTables = ["athletes", "movements", "auth_sessions", "data_protection_keys"];

    /// <summary>
    /// Routes with an identifier that have an isolation case (a test calling AssertOnlyTheOwnerCanReach),
    /// or that are shared on purpose. <c>lifts/{id:guid}</c> is a shared lift, and its <c>?saved=</c> record has an isolation case (RecordRepMaxTests).
    /// </summary>
    private static readonly HashSet<string> RoutesWithIsolationCase = ["/api/v1/backups/{id:guid}", "lifts/{id:guid}", "prs/{id:guid}/edit", "prs/{id:guid}/delete", "sessions/{id:guid}", "sessions/{id:guid}/edit", "sessions/{id:guid}/delete", "sessions/{id:guid}/run", "sessions/{id:guid}/rpe", "sessions/{id:guid}/duration", "sessions/{id:guid}/parts/{position:int}/benchmark", "profile/weight/{id:guid}/edit", "profile/weight/{id:guid}/delete"];

    private readonly NotesFactory _app = new(postgres) { Settings = { ["Chalker:Api:Audience"] = "chalker-api", ["Chalker:Backups:Path"] = "/no-such-volume" } };

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public void Every_table_is_athlete_owned_or_on_the_shared_list()
    {
        using var scope = _app.Services.CreateScope();
        var model = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Model;

        foreach (var entity in model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            var owned = entity.GetRootType().GetDeclaredQueryFilters().Any(f => f.Key == "Ownership");
            Assert.True(SharedTables.Contains(table) || owned, $"Table {table} is neither shared nor filtered by Ownership (ADR 0005).");
        }
    }

    [Fact]
    public void Filters_are_bypassed_and_raw_SQL_is_used_only_in_the_sharing_namespace()
    {
        var source = Path.Combine(RepositoryRoot(), "src");
        var sharing = Path.Combine(source, "Chalker.Web", "Data", "Sharing") + Path.DirectorySeparatorChar;
        var migrations = Path.Combine(source, "Chalker.Web", "Data", "Migrations") + Path.DirectorySeparatorChar;

        var offenders = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(sharing, StringComparison.Ordinal) && !f.StartsWith(migrations, StringComparison.Ordinal))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"IgnoreQueryFilters|FromSql|SqlQuery|ExecuteSql"))
            .ToList();

        Assert.Empty(offenders);
    }

    /// <summary>
    /// The statements that go round <c>SaveChangesAsync</c>, which counts and guards the changes of an athlete (#1139): how
    /// many each file has, and why none of them needs it.
    /// </summary>
    private static readonly Dictionary<string, (int Count, string Why)> BulkStatements = new()
    {
        ["Data/ChalkerDbContext.cs"] = (2, "the count itself, and the lock of what the site receives"),
        ["Data/AppliedOnce.cs"] = (1, "a lock, before the change that counts"),
        ["Data/AthleteRows.cs"] = (12, "the rows of the athlete, whose row the reset or the deletion holds"),
        ["Pages/Profile/Reset.cshtml.cs"] = (2, "the first one counts, before the rows of the athlete go"),
        ["Pages/Index.cshtml.cs"] = (4, "messages closed by their reader: nothing of the logbook"),
        ["Pages/SignOut.cshtml.cs"] = (1, "the notifications of this browser"),
        ["Pages/Profile/Notifications.cshtml.cs"] = (2, "the notifications of this browser"),
        ["Auth/DbTicketStore.cs"] = (2, "sign-ins"),
        ["Operations/BackupStore.cs"] = (1, "a lock, rolled back"),
        ["Operations/WearablesAccount.cs"] = (2, "what Open Wearables says of a connection"),
        ["Operations/WithingsSync.cs"] = (3, "where the site is in what it receives"),
        ["Operations/SessionReminders.cs"] = (3, "what the site has sent"),
        ["Operations/MovementCompletionNotices.cs"] = (1, "what the site has sent"),
        ["Operations/AppSwitchRequests.cs"] = (2, "a lock, then the switch itself, once nothing changed since the copy"),
        ["Operations/SwitchCommand.cs"] = (1, "a lock, for the command of the operator"),
        ["Operations/LogbookDeletion.cs"] = (1, "a lock, before the deletion after a switch"),
    };

    [Fact]
    public void Every_statement_that_goes_round_the_save_was_decided()
    {
        var web = Path.Combine(RepositoryRoot(), "src", "Chalker.Web");
        var found = Directory.GetFiles(web, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Path: Path.GetRelativePath(web, f).Replace('\\', '/'), Text: File.ReadAllText(f)))
            .Where(f => !f.Path.StartsWith("obj/", StringComparison.Ordinal) && !f.Path.StartsWith("Data/Migrations/", StringComparison.Ordinal))
            .Select(f => (f.Path, Count: Regex.Count(f.Text, @"\bExecute(Update|Delete)(Async)?\s*\(")))
            .Where(f => f.Count > 0)
            .ToDictionary(f => f.Path, f => f.Count);

        Assert.All(found, f => Assert.True(
            BulkStatements.TryGetValue(f.Key, out var decided) && decided.Count == f.Value,
            $"{f.Key} has {f.Value} ExecuteUpdate or ExecuteDelete. They go round SaveChangesAsync, which counts a change of the logbook and refuses it when the site is read only (#1139): save instead, or do both by hand, then say why here."));
        Assert.Equal(BulkStatements.Keys.Order(), found.Keys.Order());
    }

    [Fact]
    public void No_SQL_is_written_by_hand_outside_the_migrations()
    {
        var web = Path.Combine(RepositoryRoot(), "src", "Chalker.Web");
        var offenders = Directory.GetFiles(web, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Path: Path.GetRelativePath(web, f).Replace('\\', '/'), Text: File.ReadAllText(f)))
            .Where(f => !f.Path.StartsWith("obj/", StringComparison.Ordinal) && !f.Path.StartsWith("Data/Migrations/", StringComparison.Ordinal))
            .Where(f => Regex.IsMatch(f.Text, @"FromSql|SqlQuery|ExecuteSql|NpgsqlCommand|NpgsqlConnection\b|NpgsqlBatch|DbCommand|CreateCommand"))
            .Select(f => f.Path);

        Assert.Empty(offenders);
    }

    [Fact]
    public void Every_route_with_an_identifier_has_an_isolation_case()
    {
        var withIdentifier = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.Parameters.Any(p => p.Name.EndsWith("id", StringComparison.OrdinalIgnoreCase)))
            .Select(e => e.RoutePattern.RawText!)
            .Where(r => !r.StartsWith(NotesFactory.Prefix, StringComparison.Ordinal));

        Assert.All(withIdentifier, route => Assert.Contains(route, RoutesWithIsolationCase));
    }

    [Fact]
    public async Task Without_a_current_athlete_owned_rows_are_neither_read_nor_written()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var lift = await db.Movements.FirstAsync(m => m.IsLift, TestContext.Current.CancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var input = Chalker.Domain.RepMaxInput.Validate(1, "100", today, null, today).Value!;

        db.RepMaxRecords.Add(Chalker.Domain.RepMaxRecord.Create(lift.Id, input, DateTimeOffset.UtcNow));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await db.RepMaxRecords.ToListAsync(TestContext.Current.CancellationToken));
    }

    // The helper itself: it passes for a resource that only its owner can reach...
    [Fact]
    public async Task The_isolation_helper_passes_when_another_athlete_gets_404() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var created = await athleteA.Post(NotesFactory.Prefix + "private", null);
            var path = created.Headers.Location!.OriginalString;
            return new IsolationCase(
                [(HttpMethod.Get, path), (HttpMethod.Post, path)],
                async owner => Assert.Equal("unchanged", await (await owner.Get(path)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        });

    // ...and fails for one that leaks.
    [Fact]
    public async Task The_isolation_helper_fails_when_another_athlete_can_read_the_resource() =>
        await Assert.ThrowsAnyAsync<Exception>(() => _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var created = await athleteA.Post(NotesFactory.Prefix + "leaky", null);
            var path = created.Headers.Location!.OriginalString;
            return new IsolationCase([(HttpMethod.Get, path)], _ => Task.CompletedTask);
        }));

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }

    /// <summary>
    /// A test-only resource, outside the application's routes: POST /test/notes/{private|leaky} creates a note
    /// owned by the signed-in athlete; GET /test/notes/{id} reads it (the leaky kind ignores the owner);
    /// POST /test/notes/{id} changes it.
    /// </summary>
    private sealed class NotesFactory(PostgresServer postgres) : ChalkerFactory(postgres)
    {
        public const string Prefix = "/test/notes/";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(s => s.AddSingleton<IStartupFilter, Notes>());
        }

        private sealed class Notes : IStartupFilter
        {
            private readonly Dictionary<string, (Guid Owner, bool Leaky, string Text)> _notes = [];

            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                next(app);
                app.Use(async (HttpContext context, RequestDelegate _) =>
                {
                    var path = context.Request.Path.Value ?? "";
                    var athlete = context.User.AthleteId();
                    if (!path.StartsWith(Prefix, StringComparison.Ordinal) || athlete is null)
                    {
                        context.Response.StatusCode = 404;
                        return;
                    }

                    var key = path[Prefix.Length..];
                    lock (_notes)
                    {
                        if (key is "private" or "leaky")
                        {
                            var id = Guid.NewGuid().ToString();
                            _notes[id] = (athlete.Value, key == "leaky", "unchanged");
                            context.Response.Redirect(Prefix + id);
                            return;
                        }

                        if (!_notes.TryGetValue(key, out var note) || (!note.Leaky && note.Owner != athlete))
                        {
                            context.Response.StatusCode = 404;
                            return;
                        }

                        if (HttpMethods.IsPost(context.Request.Method))
                        {
                            _notes[key] = note with { Text = "changed" };
                        }
                    }

                    await context.Response.WriteAsync(_notes[key].Text);
                });
            };
        }
    }
}
