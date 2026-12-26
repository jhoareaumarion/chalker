using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Operations;

/// <summary>
/// Receives the Withings weigh-ins of the connected athletes, through Open Wearables (#833, ADR 0058). Every 15 minutes
/// it reads the last 100 days of each athlete, with a context that sees only their rows (ADR 0005, as the reminders of
/// ADR 0031), and adds the new weigh-ins, corrects those whose values changed and leaves alone those the athlete deleted.
/// Reading the same days again changes nothing, so there is no cursor to keep, and pods reading at once add nothing twice.
/// No measurement is ever logged: only counts.
/// Once per connection it also brings in the whole history Withings holds (#889, ADR 0059): it asks Open Wearables to
/// fetch it, waits on later passes until Open Wearables says the fetch is done, then reads that range once.
/// </summary>
internal sealed class WithingsSync(
    IServiceScopeFactory scopes,
    ChalkerSettings settings,
    TimeProvider time,
    ILogger<WithingsSync> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(15);

    /// <summary>The days read at each pass: the 90 that Open Wearables fetches at the connection, and a margin.</summary>
    public const int Days = 100;

    /// <summary>A fetch of history Open Wearables has not recorded after this long is asked again.</summary>
    public static readonly TimeSpan HistoryPatience = TimeSpan.FromDays(1);

    /// <summary>The clocks of Chalker and Open Wearables may differ a little: runs are looked for from a bit before the ask.</summary>
    private static readonly TimeSpan ClockMargin = TimeSpan.FromMinutes(10);

    /// <summary>One pass: every connected athlete, one after the other. One athlete's failure does not stop the others.</summary>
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
        // Disconnected on purpose: not read. Connection lost: read all the same, Open Wearables keeps what it had.
        var athletes = await shared.Athletes.AsNoTracking()
            // An athlete who switched is not read any more: the app reads for them (#1139). By an agreed date alone, they are.
            .Where(a => a.WearablesUserId != null && a.WithingsConnectedAt != null && a.SwitchedAt == null)
            .Select(a => new { a.Id, User = a.WearablesUserId!.Value, a.TimeZone, a.WithingsHistoryAskedAt, a.WithingsHistoryReadAt })
            .ToListAsync(cancellation);
        foreach (var athlete in athletes)
        {
            try
            {
                await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete.Id));
                var zone = Clock.ZoneOf(athlete.TimeZone, settings.TimeZone);
                var now = time.GetUtcNow();
                await Read(db, wearables, athlete.Id, athlete.User, now.AddDays(-Days), zone, cancellation);
                if (athlete.WithingsHistoryReadAt is null)
                {
                    await History(shared, db, wearables, athlete.Id, athlete.User, athlete.WithingsHistoryAskedAt, zone, cancellation);
                }
            }
            catch (LogbookGoneException)
            {
                logger.LogInformation("Withings sync stopped for athlete {AthleteId}: the site has no logbook of theirs any more", athlete.Id);
            }
            catch (Exception e) when (!cancellation.IsCancellationRequested)
            {
                // The type only: a message could quote a value.
                logger.LogError("Withings sync failed for athlete {AthleteId}: {Reason}", athlete.Id, e.GetType().Name);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without Open Wearables there is no Withings (ADR 0058).
        if (settings.Wearables is null)
        {
            return;
        }

        using var timer = new PeriodicTimer(Period);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await ReadAll(stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError("Withings sync failed: {Reason}", e.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    /// <summary>
    /// The history of one athlete, a step a pass: ask Open Wearables to fetch it, then, once it says the fetch is done,
    /// read the whole range once. Each step is claimed by a conditional update, so two pods never do it twice.
    /// </summary>
    private async Task History(ChalkerDbContext shared, ChalkerDbContext db, OpenWearables wearables, Guid athlete, Guid user, DateTimeOffset? askedAt, TimeZoneInfo zone, CancellationToken cancellation)
    {
        var now = time.GetUtcNow();
        if (askedAt is null)
        {
            var claimed = await shared.Athletes
                .Where(a => a.Id == athlete && a.SiteDeletedAt == null && a.WithingsHistoryAskedAt == null && a.WithingsHistoryReadAt == null)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.WithingsHistoryAskedAt, now), cancellation);
            if (claimed == 0)
            {
                return;
            }

            if (await wearables.AskHistory(WearableApp.Withings, user, cancellation))
            {
                logger.LogInformation("Withings history asked for athlete {AthleteId}", athlete);
            }
            else
            {
                // Open Wearables already said why; the next pass asks again.
                await Forget(shared, athlete, now, cancellation);
            }

            return;
        }

        var asked = askedAt.Value;
        if (await wearables.HistoryRuns(WearableApp.Withings, user, asked - ClockMargin, cancellation) is not { } runs)
        {
            return;
        }

        if (runs.Any(r => r.Done))
        {
            if (await Read(db, wearables, athlete, user, asked.AddDays(-OpenWearables.HistoryDays), zone, cancellation))
            {
                await shared.Athletes
                    .Where(a => a.Id == athlete && a.SiteDeletedAt == null && a.WithingsHistoryReadAt == null)
                    .ExecuteUpdateAsync(a => a.SetProperty(x => x.WithingsHistoryReadAt, now), cancellation);
                logger.LogInformation("Withings history read for athlete {AthleteId}", athlete);
            }
        }
        else if (runs.Count > 0 ? runs.All(r => r.Failed) : now - asked > HistoryPatience)
        {
            logger.LogWarning("Withings history not fetched for athlete {AthleteId}: asked again", athlete);
            await Forget(shared, athlete, asked, cancellation);
        }
    }

    /// <summary>Clears this ask, unless another pod has made a newer one meanwhile.</summary>
    private static Task<int> Forget(ChalkerDbContext shared, Guid athlete, DateTimeOffset asked, CancellationToken cancellation) =>
        shared.Athletes
            .Where(a => a.Id == athlete && a.WithingsHistoryAskedAt == asked && a.WithingsHistoryReadAt == null)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.WithingsHistoryAskedAt, (DateTimeOffset?)null), cancellation);

    /// <summary>Reads the weigh-ins from <paramref name="from"/> to tomorrow. False when Open Wearables did not answer.</summary>
    private async Task<bool> Read(ChalkerDbContext db, OpenWearables wearables, Guid athlete, Guid user, DateTimeOffset from, TimeZoneInfo zone, CancellationToken cancellation)
    {
        var now = time.GetUtcNow();
        // Open Wearables already said why, without a measurement; the next pass tries again.
        if (await wearables.WeighIns(user, from, now.AddDays(1), zone, cancellation) is not { } values)
        {
            return false;
        }

        var (weighIns, outOfRange) = ReceivedWeighIn.Group(values);
        var known = (await db.BodyWeights.Where(w => w.Source == BodyWeight.Withings && w.SourceAt >= from).ToListAsync(cancellation))
            .ToDictionary(w => w.SourceAt!.Value.UtcDateTime);
        var fresh = new List<ReceivedWeighIn>();
        var corrected = 0;
        foreach (var weighIn in weighIns.Where(w => w.At >= from))
        {
            if (!known.TryGetValue(weighIn.At.UtcDateTime, out var weight))
            {
                fresh.Add(weighIn);
            }
            else if (weight.Update(weighIn, now))
            {
                corrected++;
            }
        }

        await db.SaveChangesAsync(cancellation);

        // One at a time: a weigh-in another pod has just added is skipped, whatever the number of pods.
        var added = 0;
        foreach (var weighIn in fresh)
        {
            var entry = db.BodyWeights.Add(BodyWeight.Receive(weighIn, now));
            try
            {
                await db.SaveChangesAsync(cancellation);
                added++;
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                entry.State = EntityState.Detached;
            }
        }

        if (added + corrected + outOfRange > 0)
        {
            logger.LogInformation(
                "Withings sync for athlete {AthleteId}: {Added} weigh-ins added, {Corrected} corrected, {OutOfRange} out of range",
                athlete, added, corrected, outOfRange);
        }

        return true;
    }
}
