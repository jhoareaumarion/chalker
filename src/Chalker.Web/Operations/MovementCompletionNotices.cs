using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Operations;

/// <summary>
/// Tells the author of a movement that the seed completed it (#430, ADR 0040), once, on their devices. The movement
/// catalogue is shared, so the movements are read without an athlete; the devices are read as the author (ADR 0005).
/// The home page message does not depend on this: it is shown from the same movements, with or without push keys.
/// </summary>
internal sealed class MovementCompletionNotices(
    IServiceScopeFactory scopes,
    ChalkerSettings settings,
    SiteRules rules,
    TimeProvider time,
    IStringLocalizer<Resources.Common> text,
    ILogger<MovementCompletionNotices> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    /// <summary>Sends every notice due now.</summary>
    public async Task SendDue(CancellationToken cancellation)
    {
        await using var scope = scopes.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        var sender = scope.ServiceProvider.GetRequiredService<PushSender>();

        await using var shared = new ChalkerDbContext(options);
        var due = await shared.Movements.AsNoTracking()
            .Where(m => m.CreatedByAthleteId != null && m.CompletedAt != null && m.CompletionNotifiedAt == null)
            .Select(m => new { m.Id, Author = m.CreatedByAthleteId!.Value })
            .ToListAsync(cancellation);
        foreach (var movement in due)
        {
            try
            {
                // Nothing is sent to someone for whom the site is read only (#1139). Not marked: an undone switch finds it.
                if (await shared.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == movement.Author, cancellation) is not { } author || !rules.Allows(author, SiteChange.Logbook))
                {
                    continue;
                }

                // Marked before sending, in one statement: of two pods of a rolling update, one sends it.
                var claimed = await shared.Movements.Where(m => m.Id == movement.Id && m.CompletionNotifiedAt == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(m => m.CompletionNotifiedAt, time.GetUtcNow()), cancellation);
                if (claimed != 1)
                {
                    continue;
                }

                await using var db = new ChalkerDbContext(options, CurrentAthlete.For(movement.Author));
                var devices = await db.PushSubscriptions.ToListAsync(cancellation);
                // On a locked screen: the movement is not named (ADR 0027).
                var notification = new Notification(text["Completed.Push.Title"], text["Completed.Push.Body"], "/");
                var outcomes = await Task.WhenAll(devices.Select(d => sender.Send(d, notification, cancellation)));
                db.PushSubscriptions.RemoveRange(devices.Where((_, i) => outcomes[i] == PushOutcome.Gone));
                await db.SaveChangesAsync(cancellation);
            }
            catch (LogbookGoneException)
            {
                logger.LogInformation("Completion notice stopped for athlete {AthleteId}: the site has no logbook of theirs any more", movement.Author);
            }
            catch (Exception e) when (!cancellation.IsCancellationRequested)
            {
                logger.LogError(e, "Completion notice failed for movement {MovementId}", movement.Id);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without keys there is no notification feature (ADR 0027); the home page message still shows.
        if (settings.Push is null)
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
                    await SendDue(stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(e, "Completion notices failed");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
