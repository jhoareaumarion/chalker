using System.Collections.Concurrent;
using System.Data;
using System.IO.Pipelines;
using System.Security.Claims;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// All the rows of the athlete of the token, for the app that takes over from the site (#1089, ADR 0066 section 5). They are
/// read under the ownership filter (ADR 0005), written as they are read, and never logged. The shape is in
/// docs/reference/athlete-export.md: raise <see cref="Format"/> when a change to it would mislead an app already installed.
/// </summary>
internal static class AppExport
{
    public const int Format = 1;

    /// <summary>Sessions held in memory at a time.</summary>
    private const int SessionBatch = 50;

    /// <summary>Records of the watches held in memory at a time: a long workout is several hundred kilobytes.</summary>
    private const int RecordBatch = 5;

    /// <summary>What waits in memory before it is sent.</summary>
    private const int Buffer = 64 * 1024;

    /// <summary>A part of the archive of the watches ends once it is this long.</summary>
    public const int PartBytes = 4 * 1024 * 1024;

    /// <summary>The longest an export may take: it holds a connection and a snapshot of the database for as long as the phone reads.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromMinutes(10);

    public static void MapExport(this IEndpointRouteBuilder routes)
    {
        // One at a time for an athlete, who would otherwise take the connections of the others.
        var sending = new ConcurrentDictionary<Guid, byte>();
        routes.MapGet("/v1/export", async (HttpContext context, ChalkerDbContext db, SkillCatalogue skills, SiteCopies copies, TimeProvider time) =>
        {
            var athlete = context.User.AthleteId()!.Value;
            if (!sending.TryAdd(athlete, 0))
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return;
            }

            try
            {
                using var late = new CancellationTokenSource(Longest, time);
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(late.Token, context.RequestAborted);
                await Send(context.Response, db, skills, copies, athlete, time.GetUtcNow(), stop.Token);
            }
            finally
            {
                sending.TryRemove(athlete, out _);
            }
        });
        routes.MapGet("/v1/export/wearable-records", SendRecords);
    }

    private static async Task Send(HttpResponse response, ChalkerDbContext db, SkillCatalogue skills, SiteCopies copies, Guid athlete, DateTimeOffset now, CancellationToken cancellation)
    {
        // Every query sees the database as the first one did, whatever is written meanwhile.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellation);
        if (await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == athlete, cancellation) is not { } settings)
        {
            // Reset since the token was checked.
            response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (settings.Logbook is LogbookPlace.Deleted or LogbookPlace.Never)
        {
            response.StatusCode = StatusCodes.Status410Gone;
            return;
        }

        var check = await Check(db, skills, cancellation);

        response.ContentType = "application/json";
        await using var json = new Document(response.BodyWriter, cancellation);
        json.Writer.WriteStartObject();
        json.Write("format", Format);
        json.Write("exportedAt", now);
        json.Write("copy", copies.Seal(new SiteCopy(settings.Id, settings.SiteRevision, now)));
        json.Write("check", check);
        json.Write("athlete", AppExportRows.Of(settings));
        // From here an error cuts the answer short, which leaves no valid JSON: before, it is an error of its own.
        await json.Flush();
        await json.List("movements", Movements(db, athlete).AsAsyncEnumerable(), m => AppExportRows.Of(m, athlete));
        await json.List("sessions", Sessions(db, cancellation), AppExportRows.Of);
        await json.List("records", db.RepMaxRecords.AsNoTracking().OrderBy(r => r.PerformedOn).ThenBy(r => r.CreatedAt).AsAsyncEnumerable(), AppExportRows.Of);
        await json.List("dismissals", db.PrAttemptDismissals.AsNoTracking().OrderBy(d => d.CreatedAt).AsAsyncEnumerable(), AppExportRows.Of);
        await json.List("achievements", db.SkillAchievements.AsNoTracking().OrderBy(a => a.AchievedOn).ThenBy(a => a.CreatedAt).AsAsyncEnumerable(), AppExportRows.Of);
        await json.List("bodyWeights", db.BodyWeights.AsNoTracking().OrderBy(w => w.MeasuredOn).ThenBy(w => w.CreatedAt).AsAsyncEnumerable(), AppExportRows.Of);
        await json.List("workouts", db.Workouts.AsNoTracking().OrderBy(w => w.StartsAt).AsAsyncEnumerable(), AppExportRows.Of);
        await json.List("nights", db.Nights.AsNoTracking().OrderBy(n => n.WakeDate).AsAsyncEnumerable(), AppExportRows.Of);
        // The archive itself is too large for one answer: this says what its parts must bring.
        await json.List("wearableRecords", db.WearableRecords.OrderBy(r => r.Id).Select(r => new { r.Id, r.FetchedAt }).AsAsyncEnumerable(), r => r);
        json.Writer.WriteEndObject();
        await json.Flush();
    }

    /// <summary>One part of the archive of the watches: the records after an identifier, in the order of the identifiers.</summary>
    private static async Task SendRecords(HttpResponse response, ClaimsPrincipal user, ChalkerDbContext db, CancellationToken cancellation, Guid? after = null)
    {
        var athlete = user.AthleteId()!.Value;
        var wearablesUser = await db.Athletes.Where(a => a.Id == athlete).Select(a => a.WearablesUserId).SingleOrDefaultAsync(cancellation);
        var batch = await Next(after);

        response.ContentType = "application/json";
        await using var json = new Document(response.BodyWriter, cancellation);
        json.Writer.WriteStartObject();
        json.Write("format", Format);
        json.Writer.WriteStartArray("wearableRecords");
        // As above: a later error must cut the answer, not follow it.
        await json.Flush();
        while (batch.Count > 0 && json.Length < PartBytes)
        {
            foreach (var record in batch.TakeWhile(_ => json.Length < PartBytes))
            {
                await json.Item(AppExportRows.Of(record, wearablesUser));
                after = record.Id;
            }

            batch = await Next(after);
        }

        json.Writer.WriteEndArray();
        json.Write("next", batch.Count > 0 ? after : null);
        json.Writer.WriteEndObject();
        await json.Flush();

        Task<List<WearableRecord>> Next(Guid? from) => db.WearableRecords.AsNoTracking()
            .Where(r => from == null || r.Id > from).OrderBy(r => r.Id).Take(RecordBatch).ToListAsync(cancellation);
    }

    /// <summary>
    /// What the app compares its import with. Every figure is asked of the database on its own, never taken from the rows
    /// written: a row forgotten there would be missing from both.
    /// </summary>
    private static async Task<object> Check(ChalkerDbContext db, SkillCatalogue skills, CancellationToken cancellation)
    {
        // By table, under the names the tables also have in the app.
        var counts = new Dictionary<string, int>
        {
            ["sessions"] = await db.Sessions.CountAsync(cancellation),
            ["session_parts"] = await db.SessionParts.CountAsync(cancellation),
            ["strength_sets"] = await db.StrengthSets.CountAsync(cancellation),
            ["part_movements"] = await db.PartMovements.CountAsync(cancellation),
            ["part_movement_quantities"] = await db.LineQuantities.CountAsync(cancellation),
            ["planned_sets"] = await db.PlannedSets.CountAsync(cancellation),
            ["rep_max_records"] = await db.RepMaxRecords.CountAsync(cancellation),
            ["pr_attempt_dismissals"] = await db.PrAttemptDismissals.CountAsync(cancellation),
            ["skill_achievements"] = await db.SkillAchievements.CountAsync(cancellation),
            ["body_weights"] = await db.BodyWeights.CountAsync(cancellation),
            ["wearable_records"] = await db.WearableRecords.CountAsync(cancellation),
            ["workouts"] = await db.Workouts.CountAsync(cancellation),
            ["nights"] = await db.Nights.CountAsync(cancellation),
        };
        var totalsKg = new Dictionary<string, decimal>
        {
            ["strength_sets"] = await db.StrengthSets.SumAsync(s => s.Reps * s.LoadKg, cancellation),
            ["part_movement_quantities"] = await db.LineQuantities.Where(q => q.Unit == QuantityUnit.Kg).SumAsync(q => q.Value, cancellation),
            ["planned_sets"] = await db.PlannedSets.SumAsync(p => p.LoadKg ?? 0, cancellation),
            ["rep_max_records"] = await db.RepMaxRecords.SumAsync(r => r.LoadKg, cancellation),
            ["body_weights"] = await db.BodyWeights.SumAsync(w => w.WeightKg ?? 0, cancellation),
        };
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync(cancellation);
        var prs = records.GroupBy(r => (r.MovementId, r.Reps)).OrderBy(g => g.Key)
            .Select(g => PrRules.CurrentPr(g)!)
            .Select(pr => new { pr.MovementId, pr.Reps, pr.LoadKg, pr.PerformedOn });
        var levels = await db.SkillAchievements.ToDictionaryAsync(a => a.SkillKey, a => a.Level, cancellation);
        var progress = skills.Progress(levels);
        return new
        {
            Counts = counts,
            TotalsKg = totalsKg,
            Prs = prs,
            Skills = skills.All.Select(s => new { s.Key, State = progress.StateOf(s), Level = progress.LevelOf(s) }),
        };
    }

    /// <summary>The movements that a row of the athlete names, and those they added.</summary>
    private static IQueryable<Movement> Movements(ChalkerDbContext db, Guid athlete)
    {
        var used = db.StrengthSets.Select(s => s.MovementId)
            .Union(db.PartMovements.Select(m => m.MovementId))
            .Union(db.PlannedSets.Select(p => p.MovementId))
            .Union(db.RepMaxRecords.Select(r => r.MovementId))
            .Union(db.PrAttemptDismissals.Select(d => d.MovementId))
            .Union(db.Sessions.SelectMany(s => s.PlannedLifts));
        return db.Movements.AsNoTracking().Where(m => m.CreatedByAthleteId == athlete || used.Contains(m.Id)).OrderBy(m => m.NameKey);
    }

    private static async IAsyncEnumerable<Session> Sessions(ChalkerDbContext db, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        var all = await db.Sessions.OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt).ThenBy(s => s.CreatedAt).Select(s => s.Id).ToListAsync(cancellation);
        foreach (var ids in all.Chunk(SessionBatch))
        {
            var batch = await db.Sessions.AsNoTracking().AsSplitQuery()
                .Include(s => s.PlannedSets)
                .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
                .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
                .Where(s => ids.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, cancellation);
            foreach (var id in ids)
            {
                yield return batch[id];
            }
        }
    }

    /// <summary>JSON written to the phone as it is made, at the pace the phone reads it.</summary>
    private sealed class Document(PipeWriter output, CancellationToken cancellation) : IAsyncDisposable
    {
        private long _sent;

        public Utf8JsonWriter Writer { get; } = new(output, AppExportRows.Writer);

        public long Length => Writer.BytesCommitted + Writer.BytesPending;

        public void Write<T>(string name, T value)
        {
            Writer.WritePropertyName(name);
            JsonSerializer.Serialize(Writer, value, AppExportRows.Options);
        }

        public async Task List<T>(string name, IAsyncEnumerable<T> rows, Func<T, object> form)
        {
            Writer.WriteStartArray(name);
            await foreach (var row in rows.WithCancellation(cancellation))
            {
                await Item(form(row));
            }

            Writer.WriteEndArray();
        }

        public async Task Item(object value)
        {
            JsonSerializer.Serialize(Writer, value, AppExportRows.Options);
            if (Length - _sent > Buffer)
            {
                await Flush();
            }
        }

        public async Task Flush()
        {
            Writer.Flush();
            _sent = Length;
            await output.FlushAsync(cancellation);
        }

        public ValueTask DisposeAsync() => Writer.DisposeAsync();
    }
}
