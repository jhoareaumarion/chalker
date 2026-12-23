using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The load of a session and the duration that counts in it (ADR 0061 section 3): <see cref="SessionLoad"/>.</summary>
internal sealed class SessionLoads : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        // Half a minute goes up: 29 s is no duration, 30 s is a minute, 89 s one, 90 s and 150 s two and three.
        foreach (var seconds in new int?[] { null, -60, 0, 1, 29, 30, 31, 60, 89, 90, 91, 149, 150, 3569, 3570, 86400 })
        {
            yield return Of($"Rated 7, {Text(seconds)} s from the run", 7, seconds, DurationSource.Run, null);
        }

        foreach (var rating in new short?[] { null, 1, 10 })
        {
            yield return Of($"Rated {Text(rating)}, an hour typed", rating, 3600, DurationSource.Typed, null);
        }

        foreach (var source in new DurationSource?[] { null, DurationSource.Run, DurationSource.Typed })
        {
            foreach (var seconds in new int?[] { null, 0, 3600 })
            {
                foreach (var watch in new int?[] { null, 0, 3120 })
                {
                    yield return Of($"The duration that counts, {Text(seconds)} s from {source?.ToString() ?? "nowhere"} and {Text(watch)} s from the watch", 5, seconds, source, watch);
                }
            }
        }
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "no";

    private static Case Of(string name, short? rating, int? sessionSeconds, DurationSource? source, int? watchSeconds) =>
        new(name, new { rating, sessionSeconds, source, watchSeconds }, () =>
        {
            var counted = SessionLoad.Counted(sessionSeconds, source, watchSeconds);
            return new { minutes = SessionLoad.Minutes(sessionSeconds), counted, load = SessionLoad.Of(rating, counted?.Seconds) };
        });
}
