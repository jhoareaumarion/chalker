namespace Chalker.Domain;

/// <summary>A done session as the trends read it: its day, its load (null without one) and its cardio dose (null without a linked workout with zones).</summary>
public sealed record TrendSession(DateOnly PerformedOn, int? Load, int? CardioDose);

/// <summary>
/// A block of 7 days, <see cref="Start"/> to six days after: the sum of its session loads, how many of its done sessions
/// have no load, and the sum of the cardio doses of its linked workouts with zones (null when none has one).
/// </summary>
public sealed record LoadBlock(DateOnly Start, int Load, int Unloaded, int? CardioDose);

/// <summary>
/// The loads of the chart's blocks of 7 days, oldest first, the last 7 days (today included) last; <see cref="Mean"/>,
/// the mean of the <see cref="Trends.MeanBlocks"/> blocks before it, null before the history goes back so far.
/// </summary>
public sealed record LoadTrend(IReadOnlyList<LoadBlock> Blocks, double? Mean)
{
    public LoadBlock Current => Blocks[^1];

    /// <summary>The last 7 days against the mean, as a fraction (0.4 for +40 %); null without a mean, or a mean of 0.</summary>
    public double? Gap => Mean is > 0 and var mean ? (Current.Load / mean) - 1 : null;
}

/// <summary>
/// A day of the nights' chart: the 7-night gaps of the RMSSD and of the heart rate, null before the bands are active,
/// and the provider of the nights they are read from.
/// </summary>
public sealed record NightGaps(DateOnly Day, double? Rmssd, double? HeartRate, string? Provider = null);

/// <summary>
/// The sleep of a week: the mean duration of its nights; the mean bedtime, as minutes from midnight in the athlete's
/// zone; and the spread of the bedtimes, their standard deviation in minutes. <see cref="Providers"/> are those of the
/// nights counted.
/// </summary>
public sealed record SleepWeek(DateOnly Monday, int MeanSeconds, int BedtimeMinutes, int SpreadMinutes, IReadOnlyList<string> Providers);

/// <summary>
/// The last <see cref="NightBands.RecentNights"/> nights of the provider the bands follow, oldest first, the last one
/// today's waking (#1005): the sleep duration and the RMSSD of each, null for a night without one, and the usual
/// duration (the median of the baseline's nights), null before <see cref="NightBands.LeastBaseline"/> of them.
/// </summary>
public sealed record NightsWeek(IReadOnlyList<int?> Seconds, IReadOnlyList<double?> Rmssd, int? UsualSeconds, string Provider)
{
    /// <summary>The mean duration of the nights that have one, in seconds; null before <see cref="NightBands.LeastRecent"/> of them.</summary>
    public int? MeanSeconds => Seconds.OfType<int>().ToList() is { Count: >= NightBands.LeastRecent } nights ? (int)Math.Round(nights.Average(), MidpointRounding.AwayFromZero) : null;
}

/// <summary>
/// Trends (#911, ADR 0061 section 6, ADR 0064 section 5): the load of the last 7 days against the mean of the 4 blocks
/// of 7 days before, with no threshold, no risk and no label (#1012); the cardio dose beside it; the nights' 7-day gaps;
/// the sleep's mean and regularity by week, Monday to Sunday in the athlete's zone. Worked out on each view, never stored.
/// </summary>
public static class Trends
{
    /// <summary>The blocks of 7 days drawn, the last 7 days included.</summary>
    public const int Blocks = 8;

    /// <summary>The blocks before the last 7 days whose mean they are compared with.</summary>
    public const int MeanBlocks = 4;

    /// <summary>The weeks of sleep listed, last week included.</summary>
    public const int SleepWeeks = 4;

    /// <summary>The fewest nights a week needs for its sleep to be told: a spread of fewer means little.</summary>
    public const int LeastSleepNights = 3;

    /// <summary>The Monday of the week of <paramref name="day"/>.</summary>
    public static DateOnly MondayOf(DateOnly day) => Regularity.MondayOf(day);

    /// <summary>The first day the chart covers: <see cref="Blocks"/> blocks of 7 days end today.</summary>
    public static DateOnly FirstDay(DateOnly today) => today.AddDays(-7 * Blocks + 1);

    /// <summary>
    /// The loads of the done sessions up to <paramref name="today"/>, by blocks of 7 days ending today. The mean of the
    /// <see cref="MeanBlocks"/> blocks before the last one is given once the first done session, <paramref name="firstDone"/>,
    /// is on or before the first of them: they are all days of the athlete's history, a block without sessions counting as 0.
    /// </summary>
    public static LoadTrend Load(IEnumerable<TrendSession> sessions, DateOnly today, DateOnly? firstDone)
    {
        var first = FirstDay(today);
        var byBlock = sessions.Where(s => s.PerformedOn <= today && s.PerformedOn >= first).ToLookup(s => (s.PerformedOn.DayNumber - first.DayNumber) / 7);
        var blocks = Enumerable.Range(0, Blocks).Select(i =>
        {
            var block = byBlock[i].ToList();
            var doses = block.Select(s => s.CardioDose).OfType<int>().ToList();
            return new LoadBlock(first.AddDays(7 * i), block.Sum(s => s.Load ?? 0), block.Count(s => s.Load is null), doses.Count > 0 ? doses.Sum() : null);
        }).ToList();
        var before = blocks[Blocks - 1 - MeanBlocks].Start;
        double? mean = firstDone is { } done && done <= before ? blocks.Skip(Blocks - 1 - MeanBlocks).Take(MeanBlocks).Average(b => b.Load) : null;
        return new LoadTrend(blocks, mean);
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
            points.Add(new NightGaps(day, reading?.Rmssd.Gap, reading?.HeartRate?.Gap, reading?.Provider));
        }

        return points;
    }

    /// <summary>
    /// The last 7 nights as « Forme » draws them (#1005), from the nights of the provider the bands follow; null without
    /// a night of it in that week. Two watches worn the same night count once.
    /// </summary>
    public static NightsWeek? LastNights(IReadOnlyCollection<Night> nights, DateOnly today)
    {
        if (NightBands.Followed(nights, today) is not { } provider)
        {
            return null;
        }

        var mine = nights.Where(n => n.Provider == provider && n.WakeDate <= today).GroupBy(n => n.WakeDate).ToDictionary(g => g.Key, g => g.First());
        var days = Enumerable.Range(1 - NightBands.RecentNights, NightBands.RecentNights).Select(i => today.AddDays(i)).ToList();
        var week = days.Select(d => mine.GetValueOrDefault(d)).ToList();
        if (week.All(n => n is null))
        {
            return null;
        }

        var baselineFrom = days[0].AddDays(-NightBands.BaselineNights);
        var usual = mine.Values.Where(n => n.WakeDate >= baselineFrom && n.WakeDate < days[0] && n.DurationSeconds > 0).Select(n => n.DurationSeconds).Order().ToList();
        int? median = usual.Count >= NightBands.LeastBaseline
            ? (usual.Count % 2 == 1 ? usual[usual.Count / 2] : (usual[(usual.Count / 2) - 1] + usual[usual.Count / 2]) / 2)
            : null;
        return new NightsWeek([.. week.Select(n => n is { DurationSeconds: > 0 } ? n.DurationSeconds : (int?)null)], [.. week.Select(n => n?.MeanRmssd)], median, provider);
    }

    /// <summary>
    /// The sleep of the <see cref="SleepWeeks"/> full weeks before this one, last week first; a week with fewer than
    /// <see cref="LeastSleepNights"/> nights is left out. Two watches worn the same night count once: the one
    /// the bands follow wins.
    /// </summary>
    public static IReadOnlyList<SleepWeek> Sleep(IEnumerable<Night> nights, DateOnly today, TimeZoneInfo zone)
    {
        var all = nights.Where(n => n.DurationSeconds > 0 && n.WakeDate < MondayOf(today)).ToList();
        var followed = NightBands.Followed(all, MondayOf(today).AddDays(-1));
        var byDay = all.GroupBy(n => n.WakeDate).Select(g => g.OrderBy(n => n.Provider == followed ? 0 : 1).ThenBy(n => n.Provider, StringComparer.Ordinal).First());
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
                (int)Math.Round(spread, MidpointRounding.AwayFromZero),
                [.. week.Select(n => n.Provider).Distinct()]));
        }

        return weeks;
    }
}
