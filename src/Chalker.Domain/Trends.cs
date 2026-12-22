namespace Chalker.Domain;

/// <summary>A done session as the trends read it: its day, its load (null without one) and its cardio dose (null without a linked workout with zones).</summary>
public sealed record TrendSession(DateOnly PerformedOn, int? Load, int? CardioDose);

/// <summary>
/// A week, Monday to Sunday: the sum of its session loads, how many of its done sessions have no load, and the sum of
/// the cardio doses of its linked workouts with zones (null when none has one).
/// </summary>
public sealed record WeekLoad(DateOnly Monday, int Load, int Unloaded, int? CardioDose);

/// <summary>
/// The weekly loads of the chart, oldest first, this week last; <see cref="Mean"/>, the mean of the
/// <see cref="Trends.MeanWeeks"/> weeks before this one, null before there are so many full weeks of sessions.
/// </summary>
public sealed record LoadTrend(IReadOnlyList<WeekLoad> Weeks, double? Mean)
{
    public WeekLoad Current => Weeks[^1];

    /// <summary>This week against the mean, as a fraction (0.4 for +40 %); null without a mean, or a mean of 0.</summary>
    public double? Gap => Mean is > 0 and var mean ? (Current.Load / mean) - 1 : null;
}

/// <summary>A day of the nights' chart: the 7-night gaps of the RMSSD and of the heart rate, null before the bands are active.</summary>
public sealed record NightGaps(DateOnly Day, double? Rmssd, double? HeartRate);

/// <summary>
/// The sleep of a week: the mean duration of its nights; the mean bedtime, as minutes from midnight in the athlete's
/// zone; and the spread of the bedtimes, their standard deviation in minutes.
/// </summary>
public sealed record SleepWeek(DateOnly Monday, int MeanSeconds, int BedtimeMinutes, int SpreadMinutes);

/// <summary>
/// Trends over weeks (#911, ADR 0061 section 6): the weekly load against the mean of the weeks before, with no
/// threshold, no risk and no label; the cardio dose beside it; the nights' 7-day gaps; the sleep's mean and regularity.
/// Weeks run Monday to Sunday in the athlete's zone. Worked out on each view, never stored.
/// </summary>
public static class Trends
{
    /// <summary>The weeks drawn, this one included.</summary>
    public const int Weeks = 8;

    /// <summary>The weeks before this one whose mean this week is compared with.</summary>
    public const int MeanWeeks = 4;

    /// <summary>The weeks of sleep listed, last week included.</summary>
    public const int SleepWeeks = 4;

    /// <summary>The fewest nights a week needs for its sleep to be told: a spread of fewer means little.</summary>
    public const int LeastSleepNights = 3;

    /// <summary>The Monday of the week of <paramref name="day"/>.</summary>
    public static DateOnly MondayOf(DateOnly day) => Regularity.MondayOf(day);

    /// <summary>The first day the chart covers: the Monday <see cref="Weeks"/> − 1 weeks before this one.</summary>
    public static DateOnly FirstDay(DateOnly today) => MondayOf(today).AddDays(-7 * (Weeks - 1));

    /// <summary>
    /// The weekly loads of the done sessions up to <paramref name="today"/>. The mean of the <see cref="MeanWeeks"/>
    /// weeks before this one is given once the first done session, <paramref name="firstDone"/>, is on or before the
    /// first of them: they are all weeks of the athlete's history, a week without sessions counting as 0.
    /// </summary>
    public static LoadTrend Load(IEnumerable<TrendSession> sessions, DateOnly today, DateOnly? firstDone)
    {
        var monday = MondayOf(today);
        var byWeek = sessions.Where(s => s.PerformedOn <= today && s.PerformedOn >= FirstDay(today)).ToLookup(s => MondayOf(s.PerformedOn));
        var weeks = Enumerable.Range(0, Weeks).Select(i =>
        {
            var start = FirstDay(today).AddDays(7 * i);
            var week = byWeek[start].ToList();
            var doses = week.Select(s => s.CardioDose).OfType<int>().ToList();
            return new WeekLoad(start, week.Sum(s => s.Load ?? 0), week.Count(s => s.Load is null), doses.Count > 0 ? doses.Sum() : null);
        }).ToList();
        var before = monday.AddDays(-7 * MeanWeeks);
        double? mean = firstDone is { } first && first <= before ? weeks.Skip(Weeks - 1 - MeanWeeks).Take(MeanWeeks).Average(w => w.Load) : null;
        return new LoadTrend(weeks, mean);
    }

    /// <summary>
    /// One point a day from <see cref="FirstDay"/> to <paramref name="today"/>: the gaps of the 7-night means of the
    /// RMSSD and the heart rate to the 4 weeks before, as « Avant ta séance » reads them that day (<see cref="NightBands"/>).
    /// </summary>
    public static IReadOnlyList<NightGaps> Nights(IReadOnlyCollection<Night> nights, DateOnly today)
    {
        var points = new List<NightGaps>();
        for (var day = FirstDay(today); day <= today; day = day.AddDays(1))
        {
            var reading = NightBands.Read(nights, day);
            points.Add(new NightGaps(day, reading?.Rmssd.Gap, reading?.HeartRate?.Gap));
        }

        return points;
    }

    /// <summary>
    /// The sleep of the <see cref="SleepWeeks"/> full weeks before this one, last week first; a week with fewer than
    /// <see cref="LeastSleepNights"/> nights is left out. Two watches worn the same night count once: the provider of
    /// the latest night wins, as for the bands.
    /// </summary>
    public static IReadOnlyList<SleepWeek> Sleep(IEnumerable<Night> nights, DateOnly today, TimeZoneInfo zone)
    {
        var all = nights.Where(n => n.DurationSeconds > 0 && n.WakeDate < MondayOf(today)).ToList();
        var latest = all.OrderByDescending(n => n.WakeDate).ThenBy(n => n.Provider, StringComparer.Ordinal).Select(n => n.Provider).FirstOrDefault();
        var byDay = all.GroupBy(n => n.WakeDate).Select(g => g.OrderBy(n => n.Provider == latest ? 0 : 1).ThenBy(n => n.Provider, StringComparer.Ordinal).First());
        var byWeek = byDay.ToLookup(n => MondayOf(n.WakeDate));
        var weeks = new List<SleepWeek>();
        for (var i = 1; i <= SleepWeeks; i++)
        {
            var monday = MondayOf(today).AddDays(-7 * i);
            var week = byWeek[monday].ToList();
            if (week.Count < LeastSleepNights)
            {
                continue;
            }

            // Bedtimes as minutes from noon, so that 23:30 and 00:30 are an hour apart, not 23.
            var bedtimes = week.Select(n => TimeZoneInfo.ConvertTime(n.StartsAt, zone)).Select(t => ((t.Hour * 60) + t.Minute + 720) % 1440).ToList();
            var mean = bedtimes.Average();
            var spread = Math.Sqrt(bedtimes.Sum(b => (b - mean) * (b - mean)) / bedtimes.Count);
            weeks.Add(new SleepWeek(
                monday,
                (int)Math.Round(week.Average(n => n.DurationSeconds), MidpointRounding.AwayFromZero),
                ((int)Math.Round(mean, MidpointRounding.AwayFromZero) + 720) % 1440,
                (int)Math.Round(spread, MidpointRounding.AwayFromZero)));
        }

        return weeks;
    }
}
