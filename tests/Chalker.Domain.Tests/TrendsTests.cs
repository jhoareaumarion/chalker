namespace Chalker.Domain.Tests;

// #911, ADR 0061 section 6: the weekly load against the 4 weeks before, the nights' gaps and the sleep's regularity.
public class TrendsTests
{
    // A Tuesday: this week runs from Monday 21 to Sunday 27 December.
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    [Fact]
    public void Weeks_run_Monday_to_Sunday_and_this_week_is_compared_with_the_mean_of_the_four_before()
    {
        var sessions = new List<TrendSession>
        {
            new(new(2026, 12, 21), 400, 120),
            new(new(2026, 12, 22), 200, null),
            new(new(2026, 12, 22), null, null),
            // Sunday: the week before.
            new(new(2026, 12, 20), 500, null),
            new(new(2026, 12, 14), 300, null),
            new(new(2026, 12, 8), 400, null),
            // Four weeks before this one: the last week of the mean.
            new(new(2026, 11, 23), 400, null),
            // A plan of tomorrow is not done.
            new(new(2026, 12, 23), 900, null),
        };

        var trend = Trends.Load(sessions, Today, firstDone: new(2026, 11, 2));

        Assert.Equal(Trends.Weeks, trend.Weeks.Count);
        Assert.Equal(new DateOnly(2026, 11, 2), trend.Weeks[0].Monday);
        Assert.Equal(new WeekLoad(new(2026, 12, 21), 600, 1, 120), trend.Current);
        Assert.Equal([400, 0, 400, 800], trend.Weeks.Skip(3).Take(4).Select(w => w.Load));
        Assert.Equal(400, trend.Mean);
        Assert.Equal(0.5, trend.Gap);
    }

    [Fact]
    public void Before_four_full_weeks_of_sessions_there_is_no_mean_and_a_mean_of_0_gives_no_gap()
    {
        var sessions = new List<TrendSession> { new(new(2026, 12, 21), 400, null) };

        Assert.Null(Trends.Load(sessions, Today, firstDone: new(2026, 11, 24)).Mean);
        var empty = Trends.Load(sessions, Today, firstDone: new(2026, 11, 23));
        Assert.Equal(0, empty.Mean);
        Assert.Null(empty.Gap);
        Assert.Null(empty.Current.CardioDose);
    }

    [Fact]
    public void The_nights_have_one_point_a_day_and_none_before_the_bands_are_active()
    {
        var nights = Enumerable.Range(0, 30).Select(i => Night(Today.AddDays(-i), 23, 0, 7.5, i % 2 == 0 ? 55 : 65)).ToList();

        var points = Trends.Nights(nights, Today);

        Assert.Equal(51, points.Count);
        Assert.Equal((Trends.FirstDay(Today), Today), (points[0].Day, points[^1].Day));
        // The 14th night of baseline arrives 9 days ago.
        Assert.Equal(points.Select(p => p.Day >= Today.AddDays(-9)), points.Select(p => p.Rmssd is not null));
        var today = NightBands.Read(nights, Today)!;
        Assert.Equal(today.Rmssd.Gap, points[^1].Rmssd);
        Assert.Equal(today.HeartRate!.Gap, points[^1].HeartRate);
    }

    [Fact]
    public void Sleep_is_the_mean_duration_and_the_spread_of_bedtimes_across_midnight_of_full_weeks()
    {
        var nights = new List<Night>
        {
            // Last week: bedtimes 23:00, 00:00 and 01:00, 7, 8 and 6 hours.
            Night(new(2026, 12, 15), 23, 0, 7),
            Night(new(2026, 12, 17), 0, 0, 8, wakeNextDay: false),
            Night(new(2026, 12, 19), 1, 0, 6, wakeNextDay: false),
            // The week before: two nights only, left out.
            Night(new(2026, 12, 9), 23, 0, 7),
            Night(new(2026, 12, 10), 23, 0, 7),
            // Three weeks before.
            Night(new(2026, 11, 30), 22, 30, 7),
            Night(new(2026, 12, 1), 22, 30, 7),
            Night(new(2026, 12, 2), 22, 30, 7),
            // This week does not count yet.
            Night(new(2026, 12, 22), 23, 0, 7),
        };

        var weeks = Trends.Sleep(nights, Today, Paris);

        Assert.Equal([new DateOnly(2026, 12, 14), new DateOnly(2026, 11, 30)], weeks.Select(w => w.Monday));
        Assert.Equal(7 * 3600, weeks[0].MeanSeconds);
        Assert.Equal(0, weeks[0].BedtimeMinutes);
        Assert.Equal(49, weeks[0].SpreadMinutes);
        Assert.Equal((22 * 60) + 30, weeks[1].BedtimeMinutes);
        Assert.Equal(0, weeks[1].SpreadMinutes);
    }

    [Fact]
    public void Two_watches_the_same_night_count_once()
    {
        var nights = new List<Night>
        {
            Night(new(2026, 12, 15), 23, 0, 7),
            Night(new(2026, 12, 16), 23, 0, 7),
            Night(new(2026, 12, 17), 23, 0, 7),
            Night(new(2026, 12, 16), 23, 0, 3, provider: "other"),
            Night(new(2026, 12, 15), 23, 0, 3, provider: "other"),
        };

        Assert.Equal(7 * 3600, Assert.Single(Trends.Sleep(nights, Today, Paris)).MeanSeconds);
    }

    /// <summary>A night waking on <paramref name="wake"/>, gone to bed at that time in Paris the evening before (or that morning).</summary>
    private static Night Night(DateOnly wake, int hour, int minute, double hours, double rmssd = 60, bool wakeNextDay = true, string provider = "polar")
    {
        var bed = (wakeNextDay ? wake.AddDays(-1) : wake).ToDateTime(new TimeOnly(hour, minute));
        var start = new DateTimeOffset(bed, Paris.GetUtcOffset(bed));
        var seconds = (int)(hours * 3600);
        return Domain.Night.Draw(provider, wake, [$"{provider}-{wake}"], start, start.AddSeconds(seconds), seconds, rmssd, 50);
    }
}
