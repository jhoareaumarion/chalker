using System.Collections.Concurrent;

namespace Chalker.Web.Operations;

/// <summary>At most N photo readings per athlete and hour, counted in memory (ADR 0041): a guard against a loop, not a quota.</summary>
internal sealed class PhotoReadLimit(TimeProvider time)
{
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _reads = new();

    public bool TryTake(Guid athlete, int perHour)
    {
        var now = time.GetUtcNow();
        var queue = _reads.GetOrAdd(athlete, _ => new Queue<DateTimeOffset>());
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() >= TimeSpan.FromHours(1))
            {
                queue.Dequeue();
            }

            if (queue.Count >= perHour)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
