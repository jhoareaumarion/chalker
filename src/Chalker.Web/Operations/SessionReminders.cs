using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Operations;

/// <summary>
/// Reminds athletes of their planned sessions, an hour before and an hour after (ADR 0031), and celebrates their new
/// automatic PRs at 19:00 (#567, ADR 0045). Every minute, it goes through the athletes one at a time, each with a
/// context that sees only their rows (ADR 0005).
/// </summary>
internal sealed class SessionReminders(
    IServiceScopeFactory scopes,
    ChalkerSettings settings,
    SiteRules rules,
    TimeProvider time,
    IStringLocalizer<Resources.Sessions> text,
    ILogger<SessionReminders> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    /// <summary>How many bodies each reminder has: <c>Reminder.Before.Body.1</c>, <c>.2</c>...</summary>
    public const int Lines = 12;

    /// <summary>The hour, in the athlete's time zone, from which the day's new PRs are celebrated.</summary>
    private const int PrNoticeHour = 19;

    /// <summary>Sends every reminder due now.</summary>
    public async Task SendDue(CancellationToken cancellation)
    {
        await using var scope = scopes.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        var sender = scope.ServiceProvider.GetRequiredService<PushSender>();

        await using var shared = new ChalkerDbContext(options);
        var athletes = await shared.Athletes.AsNoTracking().ToListAsync(cancellation);
        // Nothing is sent about a logbook that cannot be changed here any more (#1139).
        foreach (var athlete in athletes.Where(a => rules.Allows(a, SiteChange.Logbook)))
        {
            try
            {
                await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete.Id));
                await Remind(db, sender, Clock.ZoneOf(athlete.TimeZone, settings.TimeZone), cancellation);
            }
            catch (LogbookGoneException)
            {
                logger.LogInformation("Session reminders stopped for athlete {AthleteId}: the site has no logbook of theirs any more", athlete.Id);
            }
            catch (Exception e) when (!cancellation.IsCancellationRequested)
            {
                logger.LogError(e, "Session reminders failed for one athlete");
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without keys there is no notification feature (ADR 0027).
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
                    logger.LogError(e, "Session reminders failed");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task Remind(ChalkerDbContext db, PushSender sender, TimeZoneInfo zone, CancellationToken cancellation)
    {
        var devices = await db.PushSubscriptions.ToListAsync(cancellation);
        if (devices.Count == 0)
        {
            return;
        }

        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        // A reminder is due from an hour before the plan to thirteen hours after it: yesterday to tomorrow.
        var (from, to) = (today.AddDays(-1), today.AddDays(1));
        var plans = await db.Sessions.AsNoTracking()
            .Where(s => s.IsPlanned && s.PerformedOn >= from && s.PerformedOn <= to)
            .ToListAsync(cancellation);
        foreach (var plan in plans)
        {
            // The time of a plan is the athlete's wall-clock time (ADR 0018).
            var local = plan.PerformedOn.ToDateTime(plan.PerformedAt);
            if (plan.ReminderDue(new DateTimeOffset(local, zone.GetUtcOffset(local)), now) is not { } due
                || !await Claim(db, plan, due, now, cancellation))
            {
                continue;
            }

            devices = await SendToAll(db, sender, devices, await Compose(db, plan, due), cancellation);
        }

        await CelebratePrs(db, sender, devices, zone, now, cancellation);
    }

    /// <summary>Sends to every device, forgets those that are gone, and returns the others.</summary>
    private static async Task<List<DeviceSubscription>> SendToAll(ChalkerDbContext db, PushSender sender, List<DeviceSubscription> devices, Notification notification, CancellationToken cancellation)
    {
        var outcomes = await Task.WhenAll(devices.Select(d => sender.Send(d, notification, cancellation)));
        var gone = devices.Where((_, i) => outcomes[i] == PushOutcome.Gone).ToList();
        db.PushSubscriptions.RemoveRange(gone);
        await db.SaveChangesAsync(cancellation);
        return [.. devices.Except(gone)];
    }

    /// <summary>
    /// From 19:00 until midnight, one notification names the PRs recorded automatically today and not yet celebrated.
    /// A PR recorded later that evening is sent at the next tick; a day's PRs left unsent are never sent the next day.
    /// </summary>
    private async Task CelebratePrs(ChalkerDbContext db, PushSender sender, List<DeviceSubscription> devices, TimeZoneInfo zone, DateTimeOffset now, CancellationToken cancellation)
    {
        var local = TimeZoneInfo.ConvertTime(now, zone);
        if (devices.Count == 0 || local.Hour < PrNoticeHour)
        {
            return;
        }

        var dayStart = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local.Date, zone), TimeSpan.Zero);
        var due = await db.RepMaxRecords.AsNoTracking()
            .Where(r => r.NotifiedAt == null && r.SessionId != null && r.CreatedAt >= dayStart)
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .ToListAsync(cancellation);
        // One statement per record, before sending: of two pods, each record goes with one of them.
        var claimed = new List<RepMaxRecord>();
        foreach (var record in due)
        {
            if (await db.RepMaxRecords.Where(r => r.Id == record.Id && r.NotifiedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.NotifiedAt, now), cancellation) == 1)
            {
                claimed.Add(record);
            }
        }

        if (claimed.Count > 0)
        {
            await SendToAll(db, sender, devices, await ComposePrs(db, claimed, cancellation), cancellation);
        }
    }

    /// <summary>The fixed title, the PRs (lift, load, rep count), then one of twelve sentences; a tap opens the PR board.</summary>
    private async Task<Notification> ComposePrs(ChalkerDbContext db, List<RepMaxRecord> records, CancellationToken cancellation)
    {
        var ids = records.Select(r => r.MovementId).Distinct().ToList();
        var names = await db.Movements.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name, cancellation);
        // By lift then reps: the records of one save share their instant.
        var prs = string.Join(", ", records.OrderBy(r => names.GetValueOrDefault(r.MovementId, ""), StringComparer.CurrentCulture).ThenBy(r => r.Reps).Select(r => text["PR.Notice.Prs", names.GetValueOrDefault(r.MovementId, ""), text["Load", r.LoadKg.ToString("0.##", CultureInfo.CurrentCulture)], r.Reps].Value));
        return new Notification(text["PR.Notice.Title"], $"{prs}. {text[$"PR.Notice.Body.{Random.Shared.Next(1, Lines + 1)}"]}", "/prs");
    }

    /// <summary>
    /// Marks the reminder sent before sending it, in one statement: of two pods of a rolling update, one sends it.
    /// A plan changed since it was read is left for the next minute.
    /// </summary>
    private static async Task<bool> Claim(ChalkerDbContext db, Session plan, SessionReminder due, DateTimeOffset now, CancellationToken cancellation)
    {
        var unchanged = db.Sessions.Where(s => s.Id == plan.Id && s.IsPlanned && s.PerformedOn == plan.PerformedOn && s.PerformedAt == plan.PerformedAt);
        return await (due == SessionReminder.Before
            ? unchanged.Where(s => s.RemindedBeforeAt == null).ExecuteUpdateAsync(set => set.SetProperty(s => s.RemindedBeforeAt, now), cancellation)
            : unchanged.Where(s => s.RemindedAfterAt == null).ExecuteUpdateAsync(set => set.SetProperty(s => s.RemindedAfterAt, now), cancellation)) == 1;
    }

    /// <summary>Before, the session's card; after, the page where saving validates it (#204).</summary>
    private async Task<Notification> Compose(ChalkerDbContext db, Session plan, SessionReminder due) => due == SessionReminder.Before
        ? new Notification(
            text["Reminder.Before.Title", plan.PerformedAt.ToString("HH:mm", CultureInfo.InvariantCulture)],
            Body("Before"),
            await Pages.Sessions.IndexModel.CardUrl(db, plan))
        : new Notification(text["Reminder.After.Title"], Body("After"), $"/sessions/{plan.Id}/edit");

    /// <summary>One of the lines of a reminder, drawn each time so that it does not always read the same.</summary>
    private LocalizedString Body(string reminder) => text[$"Reminder.{reminder}.Body.{Random.Shared.Next(1, Lines + 1)}"];
}
