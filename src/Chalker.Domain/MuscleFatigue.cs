namespace Chalker.Domain;

/// <summary>
/// How fatigued each muscle is estimated to be from the last days of training (#374, ADR 0036): the sum of the
/// sessions' muscle scores (<see cref="SessionMuscles.Scores"/>), each losing half of its weight every
/// <see cref="HalfLifeDays"/>. The values are conventions, not measurements; to change one, follow
/// docs/how-to/tune-the-fatigue-estimate.md.
/// </summary>
public static class MuscleFatigue
{
    public const double HalfLifeDays = 1.5;

    /// <summary>The calendar days that count, today included.</summary>
    public const int Days = 7;

    /// <summary>The fatigue from which it is high (principal), moderate (secondary) and light (support).</summary>
    public static readonly MuscleThresholds Thresholds = new(Principal: 10, Secondary: 5, Support: 2);

    /// <inheritdoc cref="Estimate" path="/param"/>
    /// <returns>The levels, or null when no muscle reaches one.</returns>
    public static MuscleLevels? Of(IEnumerable<(DateOnly PerformedOn, IReadOnlyDictionary<string, decimal> Scores)> sessions, DateOnly today) =>
        SessionMuscles.Levels(Estimate(sessions, today), Thresholds);

    /// <param name="sessions">Each done session's date and muscle scores; dates out of the window are ignored.</param>
    /// <returns>The fatigue of each muscle that was worked.</returns>
    public static IReadOnlyDictionary<string, decimal> Estimate(IEnumerable<(DateOnly PerformedOn, IReadOnlyDictionary<string, decimal> Scores)> sessions, DateOnly today)
    {
        var fatigue = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var (performedOn, scores) in sessions)
        {
            var age = today.DayNumber - performedOn.DayNumber;
            if (age is < 0 or >= Days)
            {
                continue;
            }

            var left = (decimal)Math.Pow(0.5, age / HalfLifeDays);
            foreach (var (muscle, score) in scores)
            {
                fatigue[muscle] = fatigue.GetValueOrDefault(muscle) + (score * left);
            }
        }

        return fatigue;
    }
}
