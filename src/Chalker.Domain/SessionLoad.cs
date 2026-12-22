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

    /// <summary>
    /// The duration that counts for a done session (#901, ADR 0061 section 3), and where it comes from: a typed one, then
    /// the workout linked to it, then the run's. The watch's duration is never copied to the session. Null without any.
    /// </summary>
    /// <param name="sessionSeconds">The session's own duration, typed or from the run.</param>
    /// <param name="source">Where <paramref name="sessionSeconds"/> comes from.</param>
    /// <param name="watchSeconds">The duration of the linked workout; null when none is linked.</param>
    public static CountedDuration? Counted(int? sessionSeconds, DurationSource? source, int? watchSeconds) =>
        source == DurationSource.Typed && sessionSeconds is > 0 ? new(sessionSeconds.Value, DurationOrigin.Typed)
        : watchSeconds is > 0 ? new(watchSeconds.Value, DurationOrigin.Watch)
        : sessionSeconds is > 0 ? new(sessionSeconds.Value, DurationOrigin.Run)
        : null;
}

/// <summary>The duration that counts in a session's load, and where it comes from.</summary>
public sealed record CountedDuration(int Seconds, DurationOrigin Origin);

/// <summary>Where the duration that counts comes from: typed by the athlete, the linked workout, or the run.</summary>
public enum DurationOrigin
{
    Typed,
    Watch,
    Run,
}
