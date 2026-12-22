namespace Chalker.Domain.Tests;

// #909, ADR 0061 section 5: the personal bands of the nights and the suggestion before a session.
public class NightBandsTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static Night Night(int daysAgo, double? rmssd, double? heartRate = 50, double hours = 7.5, string provider = "polar")
    {
        var wake = Today.AddDays(-daysAgo);
        var end = new DateTimeOffset(wake.ToDateTime(new TimeOnly(7, 0)), TimeSpan.Zero);
        var seconds = (int)(hours * 3600);
        return Domain.Night.Draw(provider, wake, [$"{provider}-{daysAgo}"], end.AddSeconds(-seconds), end, seconds, rmssd, heartRate);
    }

    // 28 nights of baseline alternating around 60 ms (ln SD about 0.1), then 7 recent ones at the given value.
    private static List<Night> Nights(double recent, int recentCount = 7, int baselineCount = 28, double lastHours = 7.5)
    {
        var nights = new List<Night>();
        for (var i = 0; i < baselineCount; i++)
        {
            nights.Add(Night(7 + i, i % 2 == 0 ? 60 * Math.Exp(0.1) : 60 * Math.Exp(-0.1)));
        }

        for (var i = 0; i < recentCount; i++)
        {
            nights.Add(Night(i, recent, hours: i == 0 ? lastHours : 7.5));
        }

        return nights;
    }

    // #986: the clock times of the last 7 nights, in the athlete's zone, and the usual window.
    [Fact]
    public void The_last_7_nights_come_with_their_clock_times_in_the_athletes_zone_and_the_usual_window()
    {
        var paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        var nights = Nights(60);
        // Nights of 7h30 ending at 7:00 UTC, so 8:00 in Paris in December: bedtime 0:30, 750 minutes after noon.
        var sleep = NightBands.Read(nights, Today, paris)!.Sleep!;

        Assert.Equal(7, sleep.Week.Count);
        Assert.Equal(Today.AddDays(-6), sleep.Week[0]!.WakeDate);
        Assert.Equal(new NightSpan(Today, 750, 1200), sleep.Week[^1]);
        Assert.Equal((750, 1200), (sleep.UsualBed, sleep.UsualWake));
    }

    [Fact]
    public void A_night_without_a_duration_leaves_its_slot_empty_and_the_usual_window_follows_the_median()
    {
        var nights = Nights(60);
        nights.RemoveAll(n => n.WakeDate == Today.AddDays(-2));
        nights.Add(Night(2, 60, hours: 0));
        var sleep = NightBands.Read(nights, Today)!.Sleep!;

        Assert.Null(sleep.Week[4]);
        Assert.NotNull(sleep.Week[3]);
        Assert.NotNull(sleep.Week[5]);
    }

    // ln SD of the baseline above: ±0.1 alternating over 28 nights.
    private static readonly double Sd = Math.Sqrt(28 * 0.01 / 27);

    [Fact]
    public void The_rmssd_is_read_on_its_log_against_the_28_nights_before_the_last_7()
    {
        var reading = NightBands.Read(Nights(54), Today)!;

        Assert.Equal(54, reading.Rmssd.Value, 6);
        Assert.Equal((54.0 / 60) - 1, reading.Rmssd.Gap, 6);
        Assert.Equal(60 * Math.Exp(-0.5 * Sd), reading.Rmssd.Low, 6);
        Assert.Equal(60 * Math.Exp(0.5 * Sd), reading.Rmssd.High, 6);
        Assert.Equal(Math.Log(54.0 / 60) / Sd, reading.Rmssd.Deviations, 6);
    }

    [Fact]
    public void The_heart_rate_is_read_beside_it_without_the_log()
    {
        var nights = Nights(60);
        var reading = NightBands.Read(nights, Today)!;

        Assert.NotNull(reading.HeartRate);
        Assert.Equal(50, reading.HeartRate.Value, 6);
        Assert.Equal(0, reading.HeartRate.Gap, 6);
        Assert.Equal(0, reading.HeartRate.Deviations);
    }

    [Theory]
    [InlineData(1.0, NightSuggestion.None)]
    [InlineData(0.0, NightSuggestion.None)]
    [InlineData(-0.4, NightSuggestion.None)]
    [InlineData(-0.7, NightSuggestion.Lighten)]
    [InlineData(-1.5, NightSuggestion.Recover)]
    public void The_suggestion_follows_DeBlauw_below_the_band_only(double deviations, NightSuggestion expected)
    {
        Assert.Equal(expected, NightBands.Read(Nights(60 * Math.Exp(deviations * Sd)), Today)!.Suggestion);
    }

    [Theory]
    [InlineData(5.5, true)]
    [InlineData(6.2, true)]
    [InlineData(6.5, false)]
    [InlineData(7.5, false)]
    public void A_short_night_is_under_85_percent_of_the_median_or_under_6_hours(double hours, bool isShort)
    {
        var reading = NightBands.Read(Nights(60, lastHours: hours), Today)!;

        Assert.Equal(7.5 * 3600, reading.Sleep!.UsualSeconds);
        Assert.Equal(isShort, reading.Sleep.IsShort);
        Assert.Equal(isShort ? NightSuggestion.LightenWod : NightSuggestion.None, reading.Suggestion);
    }

    [Fact]
    public void With_the_rmssd_below_the_band_its_suggestion_wins_over_a_short_night()
    {
        var reading = NightBands.Read(Nights(60 * Math.Exp(-0.7 * Sd), lastHours: 5), Today)!;

        Assert.True(reading.Sleep!.IsShort);
        Assert.Equal(NightSuggestion.Lighten, reading.Suggestion);
    }

    [Theory]
    [InlineData(3, 28)]
    [InlineData(7, 13)]
    public void Before_3_weeks_of_nights_nothing_is_read(int recent, int baseline)
    {
        Assert.Null(NightBands.Read(Nights(40, recent, baseline), Today));
    }

    // #961: the card says how many nights are still needed, the recent ones short of 4 plus the baseline short of 14.
    [Theory]
    [InlineData(3, 28, 1)]
    [InlineData(7, 13, 1)]
    [InlineData(7, 3, 11)]
    [InlineData(2, 0, 16)]
    public void Before_3_weeks_of_nights_the_ones_still_needed_are_counted(int recent, int baseline, int needed)
    {
        var wait = NightBands.Wait(Nights(40, recent, baseline), Today)!;

        Assert.Equal(new NightWait(needed, "polar"), wait);
    }

    [Fact]
    public void With_no_night_with_an_rmssd_or_once_the_bands_are_active_there_is_nothing_to_wait_for()
    {
        Assert.Null(NightBands.Wait([], Today));
        Assert.Null(NightBands.Wait(Enumerable.Range(0, 10).Select(i => Night(i, null)), Today));
        Assert.Null(NightBands.Wait(Nights(40), Today));
    }

    [Fact]
    public void The_reading_names_the_provider_of_its_nights()
    {
        Assert.Equal("polar", NightBands.Read(Nights(60), Today)!.Provider);
    }

    [Fact]
    public void Four_recent_nights_and_14_of_baseline_are_enough()
    {
        Assert.NotNull(NightBands.Read(Nights(40, 4, 14), Today));
    }

    [Fact]
    public void Nights_without_an_rmssd_do_not_count()
    {
        var nights = Nights(40, 0);
        nights.AddRange(Enumerable.Range(0, 7).Select(i => Night(i, i < 3 ? 40 : null)));

        Assert.Null(NightBands.Read(nights, Today));
    }

    [Fact]
    public void The_baseline_starts_again_when_the_provider_changes()
    {
        var nights = Nights(40).Select(n => n.WakeDate < Today.AddDays(-15) ? Night(Today.DayNumber - n.WakeDate.DayNumber, n.MeanRmssd, provider: "garmin") : n).ToList();

        Assert.Null(NightBands.Read(nights, Today));
    }

    [Fact]
    public void A_second_watch_worn_the_same_nights_is_not_a_change()
    {
        var nights = Nights(40);
        nights.Add(Night(10, 80, provider: "garmin"));

        Assert.NotNull(NightBands.Read(nights, Today));
    }

    [Fact]
    public void The_baseline_starts_again_after_14_nights_in_a_row_without_data()
    {
        // 28 nights of baseline, then 14 without data, then 7 recent: the baseline is gone.
        var nights = Enumerable.Range(21, 28).Select(i => Night(i, 60)).Concat(Enumerable.Range(0, 7).Select(i => Night(i, 40))).ToList();
        Assert.Null(NightBands.Read(nights, Today));

        // 13 without data keep it.
        nights = [.. Enumerable.Range(20, 28).Select(i => Night(i, i % 2 == 0 ? 66 : 55)), .. Enumerable.Range(0, 7).Select(i => Night(i, 40))];
        Assert.NotNull(NightBands.Read(nights, Today));
    }

    [Fact]
    public void Nights_after_today_are_not_read()
    {
        var nights = Nights(60);
        nights.AddRange(Enumerable.Range(1, 7).Select(i => Night(-i, 20)));

        Assert.Equal(NightSuggestion.None, NightBands.Read(nights, Today)!.Suggestion);
    }

    [Fact]
    public void Without_a_night_today_there_is_no_last_night()
    {
        var nights = Nights(60).Where(n => n.WakeDate != Today).ToList();

        Assert.Null(NightBands.Read(nights, Today)!.Sleep);
    }

    // #983, ADR 0062 section 4: Garmin overestimates sleep, so only the athlete's own usual night counts.
    [Theory]
    [InlineData("polar", 5.9, true)]
    [InlineData("garmin", 5.9, false)]
    [InlineData("garmin", 5.4, true)]
    public void For_Garmin_a_short_night_is_only_one_under_85_percent_of_the_usual(string provider, double hours, bool isShort)
    {
        // Usual nights of 6 h 30: 85 % is about 5 h 31.
        var nights = Enumerable.Range(0, 35).Select(i => Night(i, i % 2 == 0 ? 66 : 55, hours: i == 0 ? hours : 6.5, provider: provider)).ToList();

        Assert.Equal(isShort, NightBands.Read(nights, Today)!.Sleep!.IsShort);
    }

    // #983, ADR 0062 section 5.
    [Theory]
    [InlineData("garmin", "polar")]
    [InlineData("polar", "garmin")]
    public void When_two_watches_gave_the_last_night_the_one_with_more_nights_in_the_baseline_is_followed(string old, string recent)
    {
        var nights = Enumerable.Range(0, 35).Select(i => Night(i, i % 2 == 0 ? 66 : 55, provider: old)).ToList();
        nights.AddRange(Enumerable.Range(0, 10).Select(i => Night(i, 90, provider: recent)));

        Assert.Equal(old, NightBands.Read(nights, Today)!.Provider);
        Assert.Equal(old, NightBands.Followed(nights, Today));

        // The old one left aside last night: the bands start again with the new one, as on any change of watch.
        nights.RemoveAll(n => n.Provider == old && n.WakeDate == Today);
        Assert.Null(NightBands.Read(nights, Today));
        Assert.Equal(recent, NightBands.Followed(nights, Today));
    }

    [Fact]
    public void Without_a_night_no_watch_is_followed() => Assert.Null(NightBands.Followed([], Today));
}
