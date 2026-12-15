namespace Chalker.Domain;

/// <summary>
/// How much each muscle was trained lately (#387, ADR 0039): its session scores (<see cref="SessionMuscles.Scores"/>) over
/// the last <see cref="Days"/> days, as an average per week. The values are conventions, not measurements: no study
/// gives them (docs/reference/muscle-volume.md).
/// </summary>
public static class MuscleVolume
{
    /// <summary>The calendar days that count, today included.</summary>
    public const int Days = 21;

    /// <summary>The fewest days of history the weekly average is divided over, so that one session is not extrapolated.</summary>
    public const int MinDays = 7;

    /// <summary>Any work at all: a muscle below it has none.</summary>
    private const decimal AnyWork = 0.001m;

    /// <summary>The weekly volume at which the priority of a muscle falls to nothing (<see cref="MusclePriority"/>).</summary>
    public const decimal Full = 10;

    /// <summary>The weekly volume from which it is high (principal), medium (secondary) and low (support).</summary>
    public static readonly MuscleThresholds Thresholds = new(Principal: 10, Secondary: 5, Support: AnyWork);

    /// <summary>
    /// The days the average is taken over: those since the athlete's first done session, today included, between
    /// <see cref="MinDays"/> and <see cref="Days"/>. A history shorter than <see cref="Days"/> makes the volume provisional.
    /// </summary>
    public static int HistoryDays(DateOnly firstDone, DateOnly today) => Math.Clamp(today.DayNumber - firstDone.DayNumber + 1, MinDays, Days);

    /// <param name="sessions">Each done session's date and muscle scores; dates out of the window are ignored.</param>
    /// <param name="historyDays">See <see cref="HistoryDays"/>.</param>
    /// <returns>The weekly volume of each muscle that was worked.</returns>
    public static IReadOnlyDictionary<string, decimal> Of(
        IEnumerable<(DateOnly PerformedOn, IReadOnlyDictionary<string, decimal> Scores)> sessions, DateOnly today, int historyDays)
    {
        var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var (performedOn, scores) in sessions)
        {
            var age = today.DayNumber - performedOn.DayNumber;
            if (age is < 0 or >= Days)
            {
                continue;
            }

            foreach (var (muscle, score) in scores)
            {
                total[muscle] = total.GetValueOrDefault(muscle) + score;
            }
        }

        var weeks = historyDays / 7m;
        return total.ToDictionary(t => t.Key, t => t.Value / weeks, StringComparer.Ordinal);
    }

    /// <summary>The levels of a weekly volume; null when no muscle was worked. The muscles it leaves out have none.</summary>
    public static MuscleLevels? Levels(IReadOnlyDictionary<string, decimal> volume) => SessionMuscles.Levels(volume, Thresholds);
}
