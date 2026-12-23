using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The load of the last 7 days against the 4 blocks before (ADR 0064 section 5): <see cref="Domain.Trends.Load"/>.</summary>
internal sealed class LoadTrends : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No session", null);
        yield return Of("Blocks with and without sessions", 56,
            Session(6, 400, 120), Session(0, 200), Session(0, null), Session(7, 500), Session(13, 300), Session(20, 400), Session(34, 400), Session(56, 900), Session(-1, 900));
        yield return Of("The first and the last day of each block", 100, [.. Enumerable.Range(0, 8).SelectMany(i => new[] { Session(7 * i, 100 + i), Session((7 * i) + 6, 10 * (i + 1)) })]);
        yield return Of("Just before the chart", 55, Session(55, 300), Session(56, 900));
        yield return Of("The history starts on the first day of the mean", 34, Session(34, 401), Session(0, 100));
        yield return Of("The history starts a day later", 33, Session(33, 400), Session(0, 100));
        yield return Of("A mean of 0 gives no gap", 40, Session(40, null), Session(0, 400));
        yield return Of("A mean that is not whole", 40, Session(33, 401), Session(20, 100), Session(8, 1), Session(2, 333));
        yield return Of("Nothing in the last 7 days", 40, Session(20, 400));
        yield return Of("Sessions without a load only", 40, Session(1, null, 80), Session(2, null, 45), Session(3, null));
        yield return Of("A load and a dose of 0", 40, Session(1, 0, 0));
        yield return Of("On a Monday", 50, new DateOnly(2026, 12, 21), new(new(2026, 12, 21), 300, null), new(new(2026, 12, 15), 100, null), new(new(2026, 12, 14), 700, null));
    }

    private static TrendSession Session(int daysAgo, int? load, int? dose = null) => new(Today.AddDays(-daysAgo), load, dose);

    private static Case Of(string name, int? firstDaysAgo, params TrendSession[] sessions) => Of(name, firstDaysAgo, Today, sessions);

    private static Case Of(string name, int? firstDaysAgo, DateOnly today, params TrendSession[] sessions)
    {
        DateOnly? firstDone = firstDaysAgo is { } days ? today.AddDays(-days) : null;
        return new(name, new { sessions, today, firstDone }, () =>
        {
            var trend = Domain.Trends.Load(sessions, today, firstDone);
            return new { trend, current = trend.Current, gap = trend.Gap };
        });
    }
}
