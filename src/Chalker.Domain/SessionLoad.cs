namespace Chalker.Domain;

/// <summary>
/// The load of a session (ADR 0061 section 3): the athlete's rating, 1 to 10 as given, times the duration in minutes,
/// in arbitrary units. Worked out on each view, never stored.
/// </summary>
public static class SessionLoad
{
    /// <summary>
    /// The whole minutes of a duration, rounded to the nearest, so that the figure shown and the one multiplied are the
    /// same; null for no duration or one under half a minute.
    /// </summary>
    public static int? Minutes(int? durationSeconds) =>
        durationSeconds is > 0 && (int)Math.Round(durationSeconds.Value / 60.0, MidpointRounding.AwayFromZero) is > 0 and var minutes ? minutes : null;

    /// <summary>The load, a whole number; null without a rating or without a duration.</summary>
    public static int? Of(short? rating, int? durationSeconds) =>
        rating is { } rpe && Minutes(durationSeconds) is { } minutes ? rpe * minutes : null;
}
