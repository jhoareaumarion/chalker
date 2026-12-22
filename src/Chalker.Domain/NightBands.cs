namespace Chalker.Domain;

/// <summary>What the nights suggest for today's session (#909, ADR 0061 section 5, from DeBlauw 2021).</summary>
public enum NightSuggestion
{
    /// <summary>Within the usual values or above them: nothing to adjust, and nothing is shown.</summary>
    None,

    /// <summary>The RMSSD 0.5 to 1 SD below: loads and WOD volume about −25 %.</summary>
    Lighten,

    /// <summary>The RMSSD more than 1 SD below: about 20 easy minutes in place of the parts.</summary>
    Recover,

    /// <summary>A short last night alone: the WOD's volume lightened, the strength kept.</summary>
    LightenWod,
}

/// <summary>
/// A value of the last nights against the athlete's usual ones: <see cref="Value"/>, the mean of the recent nights back
/// in its unit (ms or bpm); <see cref="Gap"/>, its gap to the baseline as a fraction (−0.08 for −8 %); <see cref="Low"/>
/// and <see cref="High"/>, the usual values, the baseline's mean ± <see cref="NightBands.BandSd"/> SD back in the unit;
/// <see cref="Deviations"/>, how many baseline SD the recent mean stands from the baseline's (negative below), 0 when
/// the baseline does not vary.
/// </summary>
public sealed record NightBand(double Value, double Gap, double Low, double High, double Deviations);

/// <summary>
/// One night as a span on the clock (#986): <see cref="Bed"/> and <see cref="Wake"/> in minutes from noon of the day
/// before waking, in the athlete's zone, so that 23:30 and 00:30 are an hour apart (<see cref="Wake"/> is always after
/// <see cref="Bed"/>, past 1440 for a wake-up after the next noon).
/// </summary>
public sealed record NightSpan(DateOnly WakeDate, int Bed, int Wake);

/// <summary>
/// Last night's sleep, in seconds, against the median of the nights before it; and the timing around it, as context
/// only (#986): <see cref="Week"/>, the last 7 nights oldest first, last night the last, null for a night without a
/// duration; <see cref="UsualBed"/> and <see cref="UsualWake"/>, the medians of the same nights as the usual duration.
/// </summary>
public sealed record LastNight(int Seconds, int UsualSeconds, bool IsShort, IReadOnlyList<NightSpan?> Week, int UsualBed, int UsualWake);

/// <summary>
/// The bands of an athlete's nights on a day (ADR 0061 section 5): the nocturnal RMSSD, which the suggestion follows;
/// the nocturnal heart rate, read beside it (null without enough nights of it); last night's sleep (null without a
/// night today, or without enough nights before it); the provider of the nights it reads.
/// </summary>
public sealed record NightReading(NightBand Rmssd, NightBand? HeartRate, LastNight? Sleep, NightSuggestion Suggestion, string Provider);

/// <summary>
/// The bands are not active yet (#961): <see cref="Nights"/> is how many nights of the provider are still needed before
/// they are, at least one; <see cref="Provider"/> is where the nights come from.
/// </summary>
public sealed record NightWait(int Nights, string Provider);

/// <summary>
/// Personal bands from the nights a watch recorded (#909, ADR 0061 section 5). The conventions are constants, listed
/// in docs/reference/session-preparation.md; changing the method needs an ADR.
/// </summary>
public static class NightBands
{
    /// <summary>The recent nights: the last 7, today's waking included.</summary>
    public const int RecentNights = 7;

    /// <summary>The fewest of the recent nights with a value.</summary>
    public const int LeastRecent = 4;

    /// <summary>The baseline: the 28 nights before the recent ones.</summary>
    public const int BaselineNights = 28;

    /// <summary>The fewest nights of the baseline with a value. With <see cref="LeastRecent"/>, about 3 weeks of nights.</summary>
    public const int LeastBaseline = 14;

    /// <summary>So many nights in a row without data start the baseline again (a break, a watch left in a drawer).</summary>
    public const int BreakNights = 14;

    /// <summary>The usual values are the baseline's mean ± so many SD; within them, or above, nothing is suggested.</summary>
    public const double BandSd = 0.5;

    /// <summary>Further below than so many SD, active recovery is suggested rather than lightening.</summary>
    public const double RecoverSd = 1.0;

    /// <summary>A night shorter than this share of the usual one is short.</summary>
    public const double ShortShare = 0.85;

    /// <summary>
    /// A night shorter than this is short, whatever the usual one; not for Garmin, which overestimates sleep, so that the
    /// limit would miss real short nights (#983, ADR 0062 section 4).
    /// </summary>
    public const int ShortSeconds = 6 * 3600;

    /// <summary>
    /// The reading of <paramref name="nights"/>, the athlete's, on <paramref name="today"/>; null before the bands are
    /// active: fewer than <see cref="LeastRecent"/> recent nights or <see cref="LeastBaseline"/> of baseline with an RMSSD.
    /// <paramref name="zone"/> is the athlete's, for the clock times of the nights (UTC when not given).
    /// </summary>
    public static NightReading? Read(IEnumerable<Night> nights, DateOnly today, TimeZoneInfo? zone = null)
    {
        var current = Current(nights, today);
        var recentFrom = today.AddDays(1 - RecentNights);
        var baselineFrom = recentFrom.AddDays(-BaselineNights);
        var recent = current.Where(n => n.WakeDate >= recentFrom).ToList();
        var baseline = current.Where(n => n.WakeDate >= baselineFrom && n.WakeDate < recentFrom).ToList();
        // The RMSSD is read on its log, as the studies do: its spread grows with it.
        if (Band(recent, baseline, n => n.MeanRmssd is { } ms ? Math.Log(ms) : null, Math.Exp) is not { } rmssd)
        {
            return null;
        }

        var sleep = Sleep(current, today, zone ?? TimeZoneInfo.Utc);
        var suggestion = rmssd.Deviations < -RecoverSd ? NightSuggestion.Recover
            : rmssd.Deviations < -BandSd ? NightSuggestion.Lighten
            : sleep is { IsShort: true } ? NightSuggestion.LightenWod
            : NightSuggestion.None;
        return new NightReading(rmssd, Band(recent, baseline, n => n.MeanHeartRate, value => value), sleep, suggestion, current[0].Provider);
    }

    /// <summary>
    /// How many nights are still needed before the bands are active, when <see cref="Read"/> gives null (#961): the
    /// recent nights short of <see cref="LeastRecent"/> plus the baseline nights short of <see cref="LeastBaseline"/>,
    /// counted from the nights with an RMSSD. Null when there is no such night at all.
    /// </summary>
    public static NightWait? Wait(IEnumerable<Night> nights, DateOnly today)
    {
        var current = Current(nights, today).Where(n => n.MeanRmssd is not null).ToList();
        if (current.Count == 0)
        {
            return null;
        }

        var recentFrom = today.AddDays(1 - RecentNights);
        var baselineFrom = recentFrom.AddDays(-BaselineNights);
        var recent = current.Count(n => n.WakeDate >= recentFrom);
        var baseline = current.Count(n => n.WakeDate >= baselineFrom && n.WakeDate < recentFrom);
        var missing = Math.Max(0, LeastRecent - recent) + Math.Max(0, LeastBaseline - baseline);
        return missing == 0 ? null : new NightWait(missing, current[0].Provider);
    }

    /// <summary>
    /// The provider the bands follow on <paramref name="today"/>, that of the latest night; null without a night. When two
    /// watches gave it, the one with more nights in the current baseline, so that wearing a new watch beside the old one
    /// starts nothing again (#983, ADR 0062 section 5).
    /// </summary>
    public static string? Followed(IEnumerable<Night> nights, DateOnly today) => Current(nights, today).FirstOrDefault()?.Provider;

    /// <summary>
    /// The nights the bands read: those of the provider followed, back to the last change of provider or to
    /// the last break of <see cref="BreakNights"/> nights without data. A night another provider recorded on a date this
    /// one also has is not a change: two watches worn together.
    /// </summary>
    private static List<Night> Current(IEnumerable<Night> nights, DateOnly today)
    {
        var ordered = nights.Where(n => n.WakeDate <= today).OrderByDescending(n => n.WakeDate).ThenBy(n => n.Provider, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0)
        {
            return [];
        }

        var baselineEnd = today.AddDays(1 - RecentNights);
        return ordered.Where(n => n.WakeDate == ordered[0].WakeDate)
            .Select(n => Of(ordered, n.Provider, today))
            .MaxBy(kept => (kept.Count(n => n.WakeDate < baselineEnd && n.WakeDate >= baselineEnd.AddDays(-BaselineNights)), kept.Count))!;
    }

    private static List<Night> Of(List<Night> ordered, string provider, DateOnly today)
    {
        var mine = ordered.Where(n => n.Provider == provider).ToList();
        var dates = mine.Select(n => n.WakeDate).ToHashSet();
        var change = ordered.Where(n => n.Provider != provider && !dates.Contains(n.WakeDate)).Select(n => n.WakeDate).DefaultIfEmpty(DateOnly.MinValue).Max();
        var kept = new List<Night>();
        var after = today.AddDays(1);
        foreach (var night in mine)
        {
            if (night.WakeDate <= change || after.DayNumber - night.WakeDate.DayNumber - 1 >= BreakNights)
            {
                break;
            }

            kept.Add(night);
            after = night.WakeDate;
        }

        return kept;
    }

    private static NightBand? Band(List<Night> recent, List<Night> baseline, Func<Night, double?> value, Func<double, double> back)
    {
        var now = recent.Select(value).OfType<double>().ToList();
        var before = baseline.Select(value).OfType<double>().ToList();
        if (now.Count < LeastRecent || before.Count < LeastBaseline)
        {
            return null;
        }

        var mean = now.Average();
        var usual = before.Average();
        var sd = Math.Sqrt(before.Sum(v => (v - usual) * (v - usual)) / (before.Count - 1));
        return new NightBand(
            back(mean),
            (back(mean) / back(usual)) - 1,
            back(usual - (BandSd * sd)),
            back(usual + (BandSd * sd)),
            sd > 0 ? (mean - usual) / sd : 0);
    }

    // Last night against the median of the 28 nights before it, and the clock times of the last 7 nights.
    private static LastNight? Sleep(List<Night> current, DateOnly today, TimeZoneInfo zone)
    {
        if (current.FirstOrDefault(n => n.WakeDate == today && n.DurationSeconds > 0) is not { } last)
        {
            return null;
        }

        var nights = current.Where(n => n.WakeDate < today && n.WakeDate >= today.AddDays(-BaselineNights) && n.DurationSeconds > 0).ToList();
        if (nights.Count < LeastBaseline)
        {
            return null;
        }

        var median = Median(nights.Select(n => n.DurationSeconds));
        var spans = nights.Select(n => Span(n, zone)).ToList();
        var week = Enumerable.Range(1 - RecentNights, RecentNights).Select(i => today.AddDays(i))
            .Select(day => current.FirstOrDefault(n => n.WakeDate == day && n.DurationSeconds > 0) is { } night ? Span(night, zone) : null).ToList();
        return new LastNight(last.DurationSeconds, median, last.DurationSeconds < ShortShare * median || (last.Provider != WearableRecord.Garmin && last.DurationSeconds < ShortSeconds),
            week, Median(spans.Select(s => s.Bed)), Median(spans.Select(s => s.Wake)));
    }

    private static NightSpan Span(Night night, TimeZoneInfo zone)
    {
        var bed = TimeZoneInfo.ConvertTime(night.StartsAt, zone);
        var minutes = (int)Math.Round((night.EndsAt - night.StartsAt).TotalMinutes);
        var from = ((bed.Hour * 60) + bed.Minute + 720) % 1440;
        return new NightSpan(night.WakeDate, from, from + minutes);
    }

    private static int Median(IEnumerable<int> values)
    {
        var sorted = values.Order().ToList();
        var half = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[half] : (sorted[half - 1] + sorted[half]) / 2;
    }
}
