using System.Collections.Concurrent;

namespace Chalker.Web.Operations;

/// <summary>At most N times per athlete within any hour, counted in memory: a restart forgets it.</summary>
internal class HourlyLimit(TimeProvider time)
{
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _taken = new();

    public bool TryTake(Guid athlete, int perHour)
    {
        var now = time.GetUtcNow();
        var queue = _taken.GetOrAdd(athlete, _ => new Queue<DateTimeOffset>());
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
