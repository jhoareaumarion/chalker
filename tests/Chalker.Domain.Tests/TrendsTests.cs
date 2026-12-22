namespace Chalker.Domain.Tests;

// #911, ADR 0061 section 6, #1012, ADR 0064 section 5: the load of the last 7 days against the 4 blocks of 7 days before, the nights' gaps and the sleep's regularity.
public class TrendsTests
{
    // A Tuesday: the last 7 days run from Wednesday 16 to Tuesday 22 December.
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    [Fact]
    public void The_last_7_days_today_included_are_compared_with_the_mean_of_the_four_blocks_of_7_days_before()
    {
        var sessions = new List<TrendSession>
        {
            // The last 7 days: the first day, a Wednesday, and today.
            new(new(2026, 12, 16), 400, 120),
            new(new(2026, 12, 22), 200, null),
            new(new(2026, 12, 22), null, null),
            // The block before: the Wednesday 9 to the Tuesday 15.
            new(new(2026, 12, 15), 500, null),
            new(new(2026, 12, 9), 300, null),
            // Two blocks before, none the one after, then the fourth before: the Wednesday 18 to the Tuesday 24 November.
            new(new(2026, 12, 2), 400, null),
            new(new(2026, 11, 18), 400, null),
            // Before the chart, and a plan of tomorrow: neither counts.
            new(new(2026, 10, 27), 900, null),
            new(new(2026, 12, 23), 900, null),
        };

        var trend = Trends.Load(sessions, Today, firstDone: new(2026, 10, 27));

        Assert.Equal(Trends.Blocks, trend.Blocks.Count);
        Assert.Equal(new DateOnly(2026, 10, 28), trend.Blocks[0].Start);
        Assert.Equal(new LoadBlock(new(2026, 12, 16), 600, 1, 120), trend.Current);
        Assert.Equal([400, 0, 400, 800], trend.Blocks.Skip(3).Take(4).Select(b => b.Load));
        Assert.Equal(400, trend.Mean);
        Assert.Equal(0.5, trend.Gap);
    }

    [Theory]
    [InlineData(2026, 12, 21)] // a Monday
    [InlineData(2026, 12, 27)] // a Sunday
    public void The_blocks_end_today_whatever_the_day_of_the_week(int year, int month, int day)
    {
        var today = new DateOnly(year, month, day);
        var sessions = new List<TrendSession> { new(today, 300, null), new(today.AddDays(-6), 100, null), new(today.AddDays(-7), 700, null) };

        var trend = Trends.Load(sessions, today, firstDone: today.AddDays(-50));

        Assert.Equal(today.AddDays(-6), trend.Current.Start);
        Assert.Equal(400, trend.Current.Load);
        Assert.Equal(700, trend.Blocks[^2].Load);
        Assert.Equal(today.AddDays(-55), Trends.FirstDay(today));
    }

    [Fact]
    public void A_block_without_a_session_counts_0_in_the_mean()
    {
        var sessions = new List<TrendSession> { new(Today.AddDays(-30), 800, null), new(Today, 100, null) };

        var trend = Trends.Load(sessions, Today, firstDone: Today.AddDays(-34));

        Assert.Equal([800, 0, 0, 0], trend.Blocks.Skip(3).Take(4).Select(b => b.Load));
        Assert.Equal(200, trend.Mean);
        Assert.Equal(-0.5, trend.Gap);
    }

    [Fact]
    public void Before_four_blocks_of_history_there_is_no_mean_and_a_mean_of_0_gives_no_gap()
    {
        var sessions = new List<TrendSession> { new(Today, 400, null) };

        // The first block of the mean starts 34 days before today.
        Assert.Null(Trends.Load(sessions, Today, firstDone: Today.AddDays(-33)).Mean);
        var empty = Trends.Load(sessions, Today, firstDone: Today.AddDays(-34));
        Assert.Equal(0, empty.Mean);
        Assert.Null(empty.Gap);
        Assert.Null(empty.Current.CardioDose);
    }

    [Fact]
    public void The_nights_have_one_point_a_day_and_none_before_the_bands_are_active()
    {
        var nights = Enumerable.Range(0, 30).Select(i => Night(Today.AddDays(-i), 23, 0, 7.5, i % 2 == 0 ? 55 : 65)).ToList();

        var points = Trends.Nights(nights, Today);

        Assert.Equal(56, points.Count);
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

    [Fact]
    public void The_last_7_nights_keep_their_place_with_a_gap_for_a_night_without_data_and_the_usual_duration_comes_from_the_28_before()
    {
        // 7 h a night for the 28 nights before the week, then 8 h on the last 3 nights and 6 h on the 2 before; two nights of the week have none.
        var nights = Enumerable.Range(7, 28).Select(i => Night(Today.AddDays(-i), 23, 0, 7))
            .Concat([Night(Today, 23, 0, 8, rmssd: 50), Night(Today.AddDays(-1), 23, 0, 8, rmssd: 50), Night(Today.AddDays(-2), 23, 0, 8, rmssd: 50),
                     Night(Today.AddDays(-4), 23, 0, 6, rmssd: 40), Night(Today.AddDays(-5), 23, 0, 6, rmssd: 40)]).ToList();

        var week = Trends.LastNights(nights, Today)!;

        Assert.Equal([null, 6 * 3600, 6 * 3600, null, 8 * 3600, 8 * 3600, 8 * 3600], week.Seconds);
        Assert.Equal([null, 40, 40, null, 50, 50, 50], week.Rmssd);
        Assert.Equal(7 * 3600, week.UsualSeconds);
        Assert.Equal((6 + 6 + 8 + 8 + 8) * 3600 / 5, week.MeanSeconds);
        Assert.Equal("polar", week.Provider);
    }

    [Fact]
    public void Fewer_than_four_nights_tell_no_mean_and_a_short_history_no_usual_duration_and_no_night_no_week()
    {
        var nights = new[] { Night(Today, 23, 0, 7), Night(Today.AddDays(-1), 23, 0, 7), Night(Today.AddDays(-2), 23, 0, 7) };

        var week = Trends.LastNights(nights, Today)!;

        Assert.Null(week.MeanSeconds);
        Assert.Null(week.UsualSeconds);
        Assert.Null(Trends.LastNights([], Today));
        Assert.Null(Trends.LastNights([Night(Today.AddDays(-9), 23, 0, 7)], Today));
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
