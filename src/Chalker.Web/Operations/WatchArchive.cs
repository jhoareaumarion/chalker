using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Operations;

/// <summary>
/// Keeps, raw, the workouts and nights of the connected watches as they arrive (#877, ADR 0058; Garmin #982, ADR 0062). Polar gives
/// only 30 days of workouts and 28 of nights, Open Wearables drops a workout's zones and samples, and « Déconnecter »
/// deletes Polar's data there: without this archive they would be lost. Each archived workout is then drawn into
/// <c>workouts</c> (#898, ADR 0061), and each night into <c>nights</c> (#907), for the athletes who disconnected too.
/// Every hour, for each athlete with a watch connected, with a context that sees only their rows (ADR 0005):
/// <list type="bullet">
/// <item>the workouts Polar lists: each one not archived yet is read once with its samples and zones, never its route;</item>
/// <item>the nights of the last 30 days: each new one, and those of the last 3 days again, since their values arrive
/// late, with the heart rate, RMSSD and breathing rate of the night, and the recovery score of its day (#955);</item>
/// <item>Garmin's workouts, from Open Wearables' common model, those of the last 3 days again, since their zones can come
/// after them; and its nights, as Polar's but without breathing rate nor recovery score.</item>
/// </list>
/// The first pass runs a minute after the start, then one every hour: deploys restart the pod often, and an hour of
/// waiting would never come, so the nights would not be read. It catches up the 30 days Polar still gives. No value is ever logged: only counts.
/// </summary>
internal sealed class WatchArchive(
    IServiceScopeFactory scopes,
    ChalkerSettings settings,
    TimeProvider time,
    IConfiguration configuration,
    ILogger<WatchArchive> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromHours(1);

    /// <summary>The wait before the first pass when <c>Chalker:Wearables:FirstPassDelay</c> is not set.</summary>
    private static readonly TimeSpan DefaultFirstPassDelay = TimeSpan.FromMinutes(1);

    /// <summary>The nights read at each pass: what Polar still gives, and a margin.</summary>
    public const int Days = 30;

    /// <summary>What is read again at each pass: Polar computes a night's values after the athlete wakes up, and Garmin's zones come after the workout.</summary>
    public const int RecentDays = 3;

    /// <summary>Around a night, the margin in which its values are read.</summary>
    public static readonly TimeSpan NightMargin = TimeSpan.FromHours(1);

    /// <summary>The values of a night that #864 may use, in Open Wearables' common model.</summary>
    public static readonly IReadOnlyList<string> NightSeries = ["heart_rate", "heart_rate_variability_rmssd", "respiratory_rate"];

    /// <summary>The values of a night that Chalker uses, all it reads of Garmin's (ADR 0062 section 1).</summary>
    public static readonly IReadOnlyList<string> GarminNightSeries = ["heart_rate", "heart_rate_variability_rmssd"];

    /// <summary>By athlete, the turn of the hourly pass and of the checks at once (#903).</summary>
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

    /// <summary>One pass: every athlete with a watch connected, one after the other. One athlete's failure does not stop the others.</summary>
    public async Task ReadAll(CancellationToken cancellation)
    {
        if (settings.Wearables is null)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        var wearables = scope.ServiceProvider.GetRequiredService<OpenWearables>();

        await using var shared = new ChalkerDbContext(options);
        // Garmin only when it is offered (ADR 0062 section 7).
        var garmin = settings.Wearables.Garmin;
        // Disconnected athletes too: what was archived before is drawn all the same (#898).
        var athletes = await shared.Athletes.AsNoTracking()
            // Not those who switched: the app reads for them (#1139).
            .Where(a => a.WearablesUserId != null && a.SwitchedAt == null)
            .Select(a => new Reader(a.Id, a.WearablesUserId!.Value, a.PolarConnectedAt != null, garmin && a.GarminConnectedAt != null, a.TimeZone))
            .ToListAsync(cancellation);
        foreach (var athlete in athletes)
        {
            try
            {
                await Read(options, wearables, athlete, nights: true, cancellation);
            }
            catch (LogbookGoneException)
            {
                logger.LogInformation("Watch archive stopped for athlete {AthleteId}: the site has no logbook of theirs any more", athlete.Id);
            }
            catch (Exception e) when (!cancellation.IsCancellationRequested)
            {
                // The type only: a message could quote a value.
                logger.LogError("Watch archive failed for athlete {AthleteId}: {Reason}", athlete.Id, e.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Checking at once (#903, ADR 0061 section 4): for one athlete with a watch connected, the workouts Polar lists now and
    /// those Open Wearables received from Garmin (#983: Garmin itself cannot be asked),
    /// archived, drawn and so matched, as the hourly pass does them. The nights wait for the hourly pass. False when the
    /// athlete has no watch connected, or Open Wearables is not configured.
    /// </summary>
    public async Task<bool> CheckWorkouts(Guid athleteId, CancellationToken cancellation)
    {
        if (settings.Wearables is null)
        {
            return false;
        }

        await using var scope = scopes.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        await using var shared = new ChalkerDbContext(options);
        var garmin = settings.Wearables.Garmin;
        var athlete = await shared.Athletes.AsNoTracking()
            .Where(a => a.Id == athleteId && a.SwitchedAt == null && a.WearablesUserId != null && (a.PolarConnectedAt != null || (garmin && a.GarminConnectedAt != null)))
            .Select(a => new Reader(a.Id, a.WearablesUserId!.Value, a.PolarConnectedAt != null, garmin && a.GarminConnectedAt != null, a.TimeZone))
            .SingleOrDefaultAsync(cancellation);
        if (athlete is null)
        {
            return false;
        }

        await Read(options, scope.ServiceProvider.GetRequiredService<OpenWearables>(), athlete, nights: false, cancellation);
        return true;
    }

    /// <summary>An athlete as the archive reads them: the Open Wearables user comes from their row, never from a request.</summary>
    private sealed record Reader(Guid Id, Guid User, bool Polar, bool Garmin, string? TimeZone)
    {
        /// <summary>The watches whose nights are read.</summary>
        public IEnumerable<string> Watches => [.. Polar ? [WearableRecord.Polar] : Array.Empty<string>(), .. Garmin ? [WearableRecord.Garmin] : Array.Empty<string>()];
    }

    /// <summary>
    /// One athlete's archive, with a context that sees only their rows (ADR 0005). The hourly pass and a check at once of
    /// the same athlete take turns, so that Polar is not read twice for the same workouts; between pods, the unique
    /// indexes keep a row from being added twice (<see cref="Add{T}"/>).
    /// </summary>
    private async Task Read(DbContextOptions<ChalkerDbContext> options, OpenWearables wearables, Reader athlete, bool nights, CancellationToken cancellation)
    {
        var turn = _turns.GetOrAdd(athlete.Id, _ => new SemaphoreSlim(1, 1));
        await turn.WaitAsync(cancellation);
        try
        {
            await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete.Id));
            var zone = Clock.ZoneOf(athlete.TimeZone, settings.TimeZone);
            var workouts = athlete.Polar ? await Workouts(db, wearables, athlete.User, zone, cancellation) : 0;
            workouts += athlete.Garmin ? await GarminWorkoutsOf(db, wearables, athlete.User, cancellation) : 0;
            var read = 0;
            var replaced = new HashSet<string>(StringComparer.Ordinal);
            foreach (var provider in nights ? athlete.Watches : [])
            {
                read += await Nights(db, wearables, athlete.User, provider, zone, replaced, cancellation);
            }

            var drawn = await Draw(db, time.GetUtcNow().AddDays(-RecentDays - 1), cancellation);
            // The nights wait for the hourly pass, as they are read only then (#903).
            var nightsDrawn = nights ? await DrawNights(db, zone, replaced, cancellation) : 0;
            if (workouts + read + drawn + nightsDrawn > 0)
            {
                logger.LogInformation("Watch archive for athlete {AthleteId}: {Workouts} workouts, {Nights} nights, {Drawn} workouts drawn, {NightsDrawn} nights drawn", athlete.Id, workouts, read, drawn, nightsDrawn);
            }
        }
        finally
        {
            turn.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (settings.Wearables is null)
        {
            return;
        }

        using var timer = new PeriodicTimer(Period);
        try
        {
            await Task.Delay(configuration.GetValue<TimeSpan?>("Chalker:Wearables:FirstPassDelay") ?? DefaultFirstPassDelay, stoppingToken);
            do
            {
                try
                {
                    await ReadAll(stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError("Watch archive failed: {Reason}", e.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>Archives the workouts not archived yet; the number added.</summary>
    private async Task<int> Workouts(ChalkerDbContext db, OpenWearables wearables, Guid user, TimeZoneInfo zone, CancellationToken cancellation)
    {
        // Open Wearables already said why; the next pass tries again.
        if (await wearables.PolarWorkouts(user, cancellation) is not { } listed)
        {
            return 0;
        }

        var known = (await db.WearableRecords
                .Where(r => r.Provider == WearableRecord.Polar && r.Kind == WearableRecord.Workout)
                .Select(r => r.SourceId)
                .ToListAsync(cancellation))
            .ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var summary in listed)
        {
            if (Text(summary, "id") is not { Length: > 0 and <= WearableRecord.SourceIdMaxLength } id || known.Contains(id))
            {
                continue;
            }

            if (await wearables.PolarWorkout(user, id, cancellation) is not { } workout || WorkoutStart(workout, zone) is not { } start)
            {
                continue;
            }

            // Asked without it; never kept, should it come all the same.
            workout.Remove("route");
            if (await Add(db, WearableRecord.Receive(WearableRecord.Polar, WearableRecord.Workout, id, start, workout.ToJsonString(), time.GetUtcNow()), cancellation))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>
    /// Archives Garmin's new workouts, from Open Wearables' common model (#982, ADR 0062 section 2), and replaces those of
    /// the last <see cref="RecentDays"/> days that changed: the zones come from a file that can arrive after the workout.
    /// Only what Chalker uses is kept (<see cref="GarminWorkouts.Keep"/>). The number added or replaced.
    /// </summary>
    private async Task<int> GarminWorkoutsOf(ChalkerDbContext db, OpenWearables wearables, Guid user, CancellationToken cancellation)
    {
        var now = time.GetUtcNow();
        if (await wearables.Workouts(user, WearableRecord.Garmin, now.AddDays(-Days), now.AddDays(1), cancellation) is not { } listed)
        {
            return 0;
        }

        var known = (await db.WearableRecords
                .Where(r => r.Provider == WearableRecord.Garmin && r.Kind == WearableRecord.Workout)
                .ToListAsync(cancellation))
            .ToDictionary(r => r.SourceId, StringComparer.Ordinal);
        var recent = now.AddDays(-RecentDays);
        var done = 0;
        foreach (var workout in listed)
        {
            if (Text(workout, "id") is not { Length: > 0 and <= WearableRecord.SourceIdMaxLength } id || Instant(workout, "start_time") is not { } start)
            {
                continue;
            }

            var data = GarminWorkouts.Keep(workout).ToJsonString();
            if (!known.TryGetValue(id, out var kept))
            {
                if (await Add(db, WearableRecord.Receive(WearableRecord.Garmin, WearableRecord.Workout, id, start, data, now), cancellation))
                {
                    done++;
                }
            }
            else if (start >= recent && !JsonNode.DeepEquals(JsonNode.Parse(kept.Data), JsonNode.Parse(data)))
            {
                kept.Replace(start, data, now);
                await db.SaveChangesAsync(cancellation);
                done++;
            }
        }

        return done;
    }

    /// <summary>
    /// Archives a watch's new nights and reads the recent ones again; the number added or replaced, the sources of those
    /// replaced being added to <paramref name="replaced"/>. Each Polar night keeps, under <c>recovery</c>, the recovery score of its day of waking up (#955): Polar's
    /// Nightly Recharge, where Open Wearables puts the night's RMSSD, as it holds no RMSSD series for Polar. An older
    /// night whose score arrived or changed takes it, without its series being read again.
    /// </summary>
    private async Task<int> Nights(ChalkerDbContext db, OpenWearables wearables, Guid user, string provider, TimeZoneInfo zone, HashSet<string> replaced, CancellationToken cancellation)
    {
        var now = time.GetUtcNow();
        if (await wearables.Sleeps(user, provider, now.AddDays(-Days), now.AddDays(1), cancellation) is not { } sleeps)
        {
            return 0;
        }

        // Polar's alone. Without an answer, each night keeps the score it has.
        var scores = provider == WearableRecord.Polar && await wearables.RecoveryScores(user, WearableRecord.Polar, now.AddDays(-Days - 2), now.AddDays(1), cancellation) is { } read
            ? ByDay(read)
            : null;
        var known = (await db.WearableRecords
                .Where(r => r.Provider == provider && r.Kind == WearableRecord.Night)
                .ToListAsync(cancellation))
            .ToDictionary(r => r.SourceId, StringComparer.Ordinal);
        var listed = sleeps.Select(s => Text(s, "id")).ToHashSet(StringComparer.Ordinal);
        var recent = now.AddDays(-RecentDays);
        var done = 0;
        foreach (var sleep in sleeps)
        {
            if (Text(sleep, "id") is not { Length: > 0 and <= WearableRecord.SourceIdMaxLength } id
                || Instant(sleep, "start_time") is not { } start || Instant(sleep, "end_time") is not { } end)
            {
                continue;
            }

            if (known.TryGetValue(id, out var kept))
            {
                // Again, should the pass that added it have stopped before.
                await Supersede(db, known, listed, start, end, replaced, cancellation);
            }

            var keptData = kept is null ? null : JsonNode.Parse(kept.Data) as JsonObject;
            var recovery = scores is null
                ? keptData?["recovery"]
                : scores.GetValueOrDefault(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(end, zone).DateTime));
            JsonObject night;
            if (kept is not null && start < recent)
            {
                if (keptData is null || JsonNode.DeepEquals(keptData["recovery"], recovery))
                {
                    continue;
                }

                night = keptData;
            }
            else
            {
                if (await wearables.Series(user, provider, start - NightMargin, end + NightMargin, provider == WearableRecord.Garmin ? GarminNightSeries : NightSeries, cancellation) is not { } series)
                {
                    continue;
                }

                night = new JsonObject
                {
                    ["sleep"] = provider == WearableRecord.Garmin ? GarminWorkouts.KeepNight(sleep) : sleep.DeepClone(),
                    ["series"] = new JsonArray([.. series.Select(s => s.DeepClone())]),
                };
            }

            night.Remove("recovery");
            if (recovery is not null)
            {
                night["recovery"] = recovery.DeepClone();
            }

            var data = night.ToJsonString();
            if (kept is null)
            {
                if (await Add(db, WearableRecord.Receive(provider, WearableRecord.Night, id, start, data, now), cancellation))
                {
                    done++;
                    await Supersede(db, known, listed, start, end, replaced, cancellation);
                }
            }
            // jsonb keeps its own order of keys: compared as JSON, not as text.
            else if (!JsonNode.DeepEquals(JsonNode.Parse(kept.Data), JsonNode.Parse(data)))
            {
                kept.Replace(start, data, now);
                await db.SaveChangesAsync(cancellation);
                replaced.Add(id);
                done++;
            }
        }

        return done;
    }

    /// <summary>
    /// Takes out of the archive the nights that a new one, from <paramref name="start"/> to <paramref name="end"/>, stands
    /// for (#982): Open Wearables makes a night sent again, corrected or completed, a new one with another identifier, and
    /// deletes the former. Both kept, a night would count twice. Only a night Open Wearables no longer lists and that
    /// overlaps the new one goes; its day is drawn again.
    /// </summary>
    private static async Task Supersede(ChalkerDbContext db, Dictionary<string, WearableRecord> known, HashSet<string?> listed, DateTimeOffset start, DateTimeOffset end, HashSet<string> replaced, CancellationToken cancellation)
    {
        foreach (var former in known.Values.Where(r => !listed.Contains(r.SourceId)).ToList())
        {
            if (JsonNode.Parse(former.Data) is JsonObject data && data["sleep"] is JsonObject sleep
                && Instant(sleep, "end_time") is { } formerEnd && former.StartsAt < end && formerEnd > start)
            {
                known.Remove(former.SourceId);
                db.WearableRecords.Remove(former);
                await db.SaveChangesAsync(cancellation);
                replaced.Add(former.SourceId);
            }
        }
    }

    /// <summary>
    /// The recovery scores by the day they are for: the date of <c>recorded_at</c> at its <c>zone_offset</c>. Polar gives
    /// its Nightly Recharge a date, the day of waking up, that Open Wearables keeps as midnight UTC without an offset.
    /// The last one of a day wins.
    /// </summary>
    private static Dictionary<DateOnly, JsonObject> ByDay(IEnumerable<JsonObject> scores)
    {
        var days = new Dictionary<DateOnly, JsonObject>();
        foreach (var score in scores.OrderBy(s => Instant(s, "recorded_at")))
        {
            if (Instant(score, "recorded_at") is { } at)
            {
                var offset = Text(score, "zone_offset") is { } text && TimeSpan.TryParse(text.TrimStart('+'), CultureInfo.InvariantCulture, out var o) && o.Duration() <= TimeSpan.FromHours(14) ? o : TimeSpan.Zero;
                days[DateOnly.FromDateTime(at.ToOffset(offset).DateTime)] = score;
            }
        }

        return days;
    }

    /// <summary>
    /// Draws into <c>nights</c> (#907) each archived night not drawn yet, and those just replaced, whose values or day of
    /// waking up may have changed. A night is one row per provider and day of waking up in the athlete's zone, drawn from
    /// every session of that day (<see cref="NightDrawing"/>), so the sessions of a day are read together. The number
    /// of nights added or redrawn.
    /// </summary>
    private static async Task<int> DrawNights(ChalkerDbContext db, TimeZoneInfo zone, HashSet<string> replaced, CancellationToken cancellation)
    {
        var sources = replaced.ToArray();
        var pending = await db.WearableRecords.AsNoTracking()
            .Where(r => r.Kind == WearableRecord.Night
                && (sources.Contains(r.SourceId) || !db.Nights.Any(n => n.Provider == r.Provider && n.SourceIds.Contains(r.SourceId))))
            .ToListAsync(cancellation);
        var days = new HashSet<(string Provider, DateOnly Day)>();
        foreach (var record in pending)
        {
            if (NightDrawing.Read(record) is { } session)
            {
                days.Add((record.Provider, NightDrawing.WakeDate(session, zone)));
            }
        }

        // A replaced night may now wake up another day: the day it was drawn for is drawn again.
        if (sources.Length > 0)
        {
            foreach (var night in await db.Nights.AsNoTracking().OrderByDescending(n => n.WakeDate).Take(Days + RecentDays + 2).ToListAsync(cancellation))
            {
                if (night.SourceIds.Any(replaced.Contains))
                {
                    days.Add((night.Provider, night.WakeDate));
                }
            }
        }

        var drawn = 0;
        foreach (var (provider, day) in days)
        {
            // Sessions that end that day start at most a day before it.
            var from = Midnight(day.AddDays(-1), zone);
            var to = Midnight(day.AddDays(1), zone);
            var sessions = (await db.WearableRecords.AsNoTracking()
                    .Where(r => r.Kind == WearableRecord.Night && r.Provider == provider && r.StartsAt >= from && r.StartsAt < to)
                    .ToListAsync(cancellation))
                .Select(NightDrawing.Read)
                .OfType<NightDrawing.Session>()
                .Where(s => NightDrawing.WakeDate(s, zone) == day)
                .ToList();
            var kept = await db.Nights.SingleOrDefaultAsync(n => n.Provider == provider && n.WakeDate == day, cancellation);
            if (sessions.Count == 0)
            {
                if (kept is not null)
                {
                    db.Nights.Remove(kept);
                    await db.SaveChangesAsync(cancellation);
                    drawn++;
                }

                continue;
            }

            var night = NightDrawing.Draw(provider, day, sessions);
            if (kept is null)
            {
                if (await Add(db, db.Nights, night, cancellation))
                {
                    drawn++;
                }
            }
            else
            {
                kept.Redraw(night.SourceIds, night.StartsAt, night.EndsAt, night.DurationSeconds, night.MeanRmssd, night.MeanHeartRate);
                if (db.ChangeTracker.HasChanges())
                {
                    await db.SaveChangesAsync(cancellation);
                    drawn++;
                }
            }
        }

        return drawn;
    }

    private static DateTimeOffset Midnight(DateOnly day, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>
    /// Draws into <c>workouts</c> each archived workout not drawn yet (#898): right after it is archived, and those
    /// archived before. Each is drawn once, but for Garmin's that started since <paramref name="recent"/>, drawn again as
    /// their record may have been replaced (#982). The number drawn.
    /// </summary>
    private static async Task<int> Draw(ChalkerDbContext db, DateTimeOffset recent, CancellationToken cancellation)
    {
        var records = await db.WearableRecords.AsNoTracking()
            .Where(r => r.Kind == WearableRecord.Workout && !db.Workouts.Any(w => w.Provider == r.Provider && w.SourceId == r.SourceId))
            .OrderBy(r => r.StartsAt)
            .ToListAsync(cancellation);
        var drawn = 0;
        foreach (var record in records)
        {
            if (DrawOne(record) is { } workout && await Add(db, db.Workouts, workout, cancellation))
            {
                drawn++;
            }
        }

        foreach (var kept in await db.Workouts.Where(w => w.Provider == WearableRecord.Garmin && w.StartsAt >= recent).ToListAsync(cancellation))
        {
            if (await db.WearableRecords.AsNoTracking().SingleOrDefaultAsync(r => r.Kind == WearableRecord.Workout && r.Provider == kept.Provider && r.SourceId == kept.SourceId, cancellation) is { } again
                && DrawOne(again) is { } redrawn)
            {
                kept.Redraw(redrawn);
                drawn += db.Entry(kept).State == EntityState.Modified ? 1 : 0;
            }
        }

        await db.SaveChangesAsync(cancellation);

        // Zones drawn wrongly before #935 (numbered from 0): a workout without zones is drawn again from its record. The
        // link to a session and the dismissal stay, as only the zones are taken.
        var bare = await db.Workouts.Where(w => w.Provider == WearableRecord.Polar && w.ZoneSeconds == null).ToListAsync(cancellation);
        foreach (var kept in bare)
        {
            var source = await db.WearableRecords.AsNoTracking()
                .SingleOrDefaultAsync(r => r.Kind == WearableRecord.Workout && r.Provider == kept.Provider && r.SourceId == kept.SourceId, cancellation);
            if (source is not null && PolarWorkouts.Draw(source) is { ZoneSeconds: not null } again)
            {
                kept.TakeZones(again);
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            drawn += bare.Count(w => w.ZoneSeconds is not null);
            await db.SaveChangesAsync(cancellation);
        }

        return drawn;
    }

    private static Workout? DrawOne(WearableRecord record) =>
        record.Provider == WearableRecord.Garmin ? GarminWorkouts.Draw(record) : PolarWorkouts.Draw(record);

    /// <summary>Adds one record; false when another pod has just added it.</summary>
    private static Task<bool> Add(ChalkerDbContext db, WearableRecord record, CancellationToken cancellation) =>
        Add(db, db.WearableRecords, record, cancellation);

    /// <summary>Adds one row; false when another pod has just added it.</summary>
    private static async Task<bool> Add<T>(ChalkerDbContext db, DbSet<T> set, T row, CancellationToken cancellation)
        where T : class
    {
        var entry = set.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellation);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>
    /// The start of a Polar workout: <c>start_time</c> is the wall clock of the watch and <c>start_time_utc_offset</c> its
    /// offset in minutes; without the offset, the athlete's zone. Null when it is not a date.
    /// </summary>
    private static DateTimeOffset? WorkoutStart(JsonObject workout, TimeZoneInfo zone)
    {
        if (!DateTime.TryParse(Text(workout, "start_time"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return null;
        }

        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var offset = workout["start_time_utc_offset"] is JsonValue value && value.TryGetValue<int>(out var minutes) && Math.Abs(minutes) <= 14 * 60
            ? TimeSpan.FromMinutes(minutes)
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }

    private static DateTimeOffset? Instant(JsonObject row, string name) =>
        DateTimeOffset.TryParse(Text(row, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;

    private static string? Text(JsonObject row, string name) =>
        row[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
