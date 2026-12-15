namespace Chalker.Domain;

/// <summary>
/// Which muscles to strengthen first (#388, ADR 0039): a muscle both little trained and little fatigued. A convention
/// that no publication backs (docs/reference/muscle-volume.md): the screens call it a suggestion, never a measure.
/// </summary>
public static class MusclePriority
{
    /// <summary>The priority from which it is high (principal), medium (secondary) and low (support).</summary>
    public static readonly MuscleThresholds Thresholds = new(Principal: 0.6m, Secondary: 0.3m, Support: 0.1m);

    /// <summary>
    /// From 0 to 1: <c>max(0, 1 − volume / <see cref="MuscleVolume.Full"/>) × max(0, 1 − fatigue / high)</c>, where high is the
    /// "Élevée" fatigue (<see cref="MuscleFatigue.Thresholds"/>), so that the priority follows that setting.
    /// </summary>
    public static decimal Of(decimal volume, decimal fatigue) =>
        Math.Max(0, 1 - (volume / MuscleVolume.Full)) * Math.Max(0, 1 - (fatigue / MuscleFatigue.Thresholds.Principal));

    /// <summary>The levels of every muscle of the map; null when none reaches the lowest.</summary>
    /// <param name="volume">See <see cref="MuscleVolume.Of"/>; a muscle missing was not worked.</param>
    /// <param name="fatigue">See <see cref="MuscleFatigue.Estimate"/>; a muscle missing is not fatigued.</param>
    public static MuscleLevels? Levels(IReadOnlyDictionary<string, decimal> volume, IReadOnlyDictionary<string, decimal> fatigue) =>
        SessionMuscles.Levels(
            MovementCatalogue.Muscles.ToDictionary(m => m, m => Of(volume.GetValueOrDefault(m), fatigue.GetValueOrDefault(m)), StringComparer.Ordinal),
            Thresholds);
}
