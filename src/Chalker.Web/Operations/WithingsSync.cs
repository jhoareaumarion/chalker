using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Operations;

/// <summary>
/// Receives the Withings weigh-ins of the connected athletes, through Open Wearables (#833, ADR 0058). Every 15 minutes
/// it reads the last 100 days of each athlete, with a context that sees only their rows (ADR 0005, as the reminders of
/// ADR 0031), and adds the new weigh-ins, corrects those whose values changed and leaves alone those the athlete deleted.
/// Reading the same days again changes nothing, so there is no cursor to keep, and two pods at once add nothing twice.
/// No measurement is ever logged: only counts.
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
            .Where(a => a.WearablesUserId != null && a.WithingsConnectedAt != null)
            .Select(a => new { a.Id, User = a.WearablesUserId!.Value, a.TimeZone })
            .ToListAsync(cancellation);
        foreach (var athlete in athletes)
        {
            try
            {
                await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete.Id));
                await Read(db, wearables, athlete.Id, athlete.User, Clock.ZoneOf(athlete.TimeZone, settings.TimeZone), cancellation);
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

    private async Task Read(ChalkerDbContext db, OpenWearables wearables, Guid athlete, Guid user, TimeZoneInfo zone, CancellationToken cancellation)
    {
        var now = time.GetUtcNow();
        var from = now.AddDays(-Days);
        // Open Wearables already said why, without a measurement; the next pass tries again.
        if (await wearables.WeighIns(user, from, now.AddDays(1), zone, cancellation) is not { } values)
        {
            return;
        }

        var (weighIns, outOfRange) = ReceivedWeighIn.Group(values);
        (int Added, int Corrected) counts;
        try
        {
            counts = await Merge(db, weighIns, from, now, cancellation);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another pod has just added some of them: read what is there now, and add the rest.
            db.ChangeTracker.Clear();
            counts = await Merge(db, weighIns, from, now, cancellation);
        }

        if (counts.Added + counts.Corrected + outOfRange > 0)
        {
            logger.LogInformation(
                "Withings sync for athlete {AthleteId}: {Added} weigh-ins added, {Corrected} corrected, {OutOfRange} out of range",
                athlete, counts.Added, counts.Corrected, outOfRange);
        }
    }

    private static async Task<(int Added, int Corrected)> Merge(ChalkerDbContext db, IReadOnlyList<ReceivedWeighIn> weighIns, DateTimeOffset from, DateTimeOffset now, CancellationToken cancellation)
    {
        var known = await db.BodyWeights.Where(w => w.Source == BodyWeight.Withings && w.SourceAt >= from).ToListAsync(cancellation);
        var byInstant = known.ToDictionary(w => w.SourceAt!.Value.UtcDateTime);
        var (added, corrected) = (0, 0);
        foreach (var weighIn in weighIns.Where(w => w.At >= from))
        {
            if (!byInstant.TryGetValue(weighIn.At.UtcDateTime, out var weight))
            {
                db.BodyWeights.Add(BodyWeight.Receive(weighIn, now));
                added++;
            }
            else if (weight.Update(weighIn, now))
            {
                corrected++;
            }
        }

        await db.SaveChangesAsync(cancellation);
        return (added, corrected);
    }
}
