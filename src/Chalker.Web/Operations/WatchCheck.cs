using Chalker.Web.Data;

namespace Chalker.Web.Operations;

/// <summary>
/// Checking the watches at once (#903, ADR 0061 section 4; every connected watch, #983): instead of waiting for the hourly pass, the archive reads one
/// athlete's workouts now, through <see cref="WatchArchive.CheckWorkouts"/>. A check runs apart from the request that
/// starts it, so that a page left or a wait given up does not stop it: what it archives late shows on the next view.
/// <list type="bullet">
/// <item><see cref="Ask"/>, when the athlete asks (« Chercher ma séance », « Réessayer »): at most once every
/// <see cref="AskedEvery"/>, to absorb a double tap; within them, the check already started is waited for.</item>
/// <item><see cref="Open"/>, when a done session with nothing linked is shown: at most once every
/// <see cref="OpenedEvery"/>, never waited for, so that a page is not slowed and a view does not hammer the watch's service.</item>
/// </list>
/// The times are kept in memory, by athlete: Chalker runs in one pod. A failure is logged by its type only (ADR 0057).
/// </summary>
internal sealed class WatchCheck(WatchArchive archive, TimeProvider time, IHostApplicationLifetime lifetime, ILogger<WatchCheck> logger)
{
    /// <summary>The least time between two checks the athlete asks for.</summary>
    public static readonly TimeSpan AskedEvery = TimeSpan.FromSeconds(15);

    /// <summary>The least time between a check and one started by opening a page.</summary>
    public static readonly TimeSpan OpenedEvery = TimeSpan.FromMinutes(5);

    /// <summary>How long the athlete's request waits for the check: then the page shows what is archived.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (DateTimeOffset At, Task Run)> _last = [];

    /// <summary>Asked by the athlete: checks, unless a check started less than 15 s ago, and waits <see cref="Wait"/> at most.</summary>
    public async Task Ask(Guid athleteId, CancellationToken cancellation)
    {
        try
        {
            await Start(athleteId, AskedEvery).WaitAsync(Wait, cancellation);
        }
        catch (TimeoutException)
        {
            // Polar's or Open Wearables' answer is slow: the page shows what is archived, and the check goes on.
        }
    }

    /// <summary>A done session with nothing linked shown: checks, unless a check started less than 5 minutes ago.</summary>
    public void Open(Guid athleteId) => Start(athleteId, OpenedEvery);

    private Task Start(Guid athleteId, TimeSpan every)
    {
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (_last.TryGetValue(athleteId, out var last) && now - last.At < every)
            {
                return last.Run;
            }

            var run = Task.Run(() => Run(athleteId));
            _last[athleteId] = (now, run);
            return run;
        }
    }

    private async Task Run(Guid athleteId)
    {
        var stopping = lifetime.ApplicationStopping;
        try
        {
            await archive.CheckWorkouts(athleteId, stopping);
        }
        catch (LogbookGoneException)
        {
            logger.LogInformation("Watch check stopped for athlete {AthleteId}: the site has no logbook of theirs any more", athleteId);
        }
        catch (Exception e) when (!stopping.IsCancellationRequested)
        {
            // The type only: a message could quote a value. Nothing is shown: the hourly pass tries again.
            logger.LogWarning("Watch check failed for athlete {AthleteId}: {Reason}", athleteId, e.GetType().Name);
        }
        catch (OperationCanceledException)
        {
            // The app stops.
        }
    }
}
