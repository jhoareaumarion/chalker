namespace Chalker.Domain;

/// <summary>How the pace of a cardio sport is said (#901, ADR 0061 section 3).</summary>
public enum PaceUnit
{
    /// <summary>Minutes per kilometre: running and walking.</summary>
    PerKilometre,

    /// <summary>Minutes per 500 m: rowing.</summary>
    Per500Metres,

    /// <summary>Kilometres per hour: cycling.</summary>
    KilometresPerHour,

    /// <summary>Minutes per 100 m: swimming.</summary>
    Per100Metres,
}

/// <summary>
/// The pace of a workout of a cardio sport (#901, ADR 0061 section 3): <see cref="Value"/> is the seconds per unit of
/// distance, or the kilometres per hour for <see cref="PaceUnit.KilometresPerHour"/>. Worked out on each view.
/// </summary>
public sealed record WorkoutPace(PaceUnit Unit, double Value)
{
    /// <summary>The unit of each cardio sport, by Open Wearables' type: the sports of <see cref="Workout.CardioSports"/>.</summary>
    public static readonly IReadOnlyDictionary<string, PaceUnit> Units = new Dictionary<string, PaceUnit>(StringComparer.Ordinal)
    {
        ["running"] = PaceUnit.PerKilometre,
        ["trail_running"] = PaceUnit.PerKilometre,
        ["treadmill"] = PaceUnit.PerKilometre,
        ["walking"] = PaceUnit.PerKilometre,
        ["rowing"] = PaceUnit.Per500Metres,
        ["rowing_machine"] = PaceUnit.Per500Metres,
        ["cycling"] = PaceUnit.KilometresPerHour,
        ["indoor_cycling"] = PaceUnit.KilometresPerHour,
        ["mountain_biking"] = PaceUnit.KilometresPerHour,
        ["cyclocross"] = PaceUnit.KilometresPerHour,
        ["swimming"] = PaceUnit.Per100Metres,
        ["pool_swimming"] = PaceUnit.Per100Metres,
        ["open_water_swimming"] = PaceUnit.Per100Metres,
    };

    /// <summary>The pace of a workout; null for a sport that is not cardio, or without a distance or a duration.</summary>
    public static WorkoutPace? Of(string sport, int? distanceMeters, int durationSeconds)
    {
        if (!Units.TryGetValue(sport, out var unit) || distanceMeters is not > 0 || durationSeconds <= 0)
        {
            return null;
        }

        var (meters, seconds) = ((double)distanceMeters.Value, (double)durationSeconds);
        return new(unit, unit switch
        {
            PaceUnit.PerKilometre => seconds / meters * 1000,
            PaceUnit.Per500Metres => seconds / meters * 500,
            PaceUnit.Per100Metres => seconds / meters * 100,
            _ => meters / 1000 / (seconds / 3600),
        });
    }
}
