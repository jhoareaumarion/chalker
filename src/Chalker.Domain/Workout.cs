namespace Chalker.Domain;

/// <summary>
/// A workout recorded by a watch, drawn from the raw archive (<see cref="WearableRecord"/>) into what Chalker's pages use
/// (#898, ADR 0061 section 2). What every provider gives through Open Wearables' common model comes first and names no
/// provider; what only a provider's pass-through gives (zones, heart rate samples, source of the heart rate) is added
/// apart, and a workout without it still exists. Nothing derived is stored: the load, Edwards' TRIMP and the pace are
/// worked out on each view.
/// </summary>
public sealed class Workout
{
    /// <summary>The heart rate came from a chest strap.</summary>
    public const string Chest = "chest";

    /// <summary>The heart rate came from the watch's optical sensor.</summary>
    public const string Wrist = "wrist";

    /// <summary>The heart rate zones, numbered 1 to 5.</summary>
    public const int Zones = 5;

    /// <summary>The step of <see cref="HeartRate"/>: enough for a graph of a phone's width and a time in zone.</summary>
    public const int HeartRateStepSeconds = 5;

    /// <summary>The longest sport kept: Open Wearables' types are short snake-case words.</summary>
    public const int SportMaxLength = 40;

    /// <summary>The longest model of a watch kept.</summary>
    public const int DeviceMaxLength = 64;

    /// <summary>A heart rate outside this range is a sensor artefact, not a value.</summary>
    public const int MinHeartRate = 20, MaxHeartRate = 250;

    /// <summary>For EF Core, which reads the properties.</summary>
    private Workout()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the athlete it is drawn for (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    /// <summary>Where it comes from, as <see cref="WearableRecord.Provider"/>.</summary>
    public string Provider { get; private set; } = "";

    /// <summary>The provider's identifier of the workout, as <see cref="WearableRecord.SourceId"/>.</summary>
    public string SourceId { get; private set; } = "";

    /// <summary>Open Wearables' type of the workout (<c>running</c>, <c>strength_training</c>, <c>other</c>...).</summary>
    public string Sport { get; private set; } = "";

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>As the watch measured it; it may be shorter than from the start to the end when the watch was paused.</summary>
    public int DurationSeconds { get; private set; }

    public short? AverageHeartRate { get; private set; }

    public short? MaximumHeartRate { get; private set; }

    public int? DistanceMeters { get; private set; }

    /// <summary>Pass-through: the seconds spent in each of the five zones, zone 1 first; null when not given.</summary>
    public int[]? ZoneSeconds { get; private set; }

    /// <summary>Pass-through: the lower limit of each zone in bpm, as the watch gave it; null with <see cref="ZoneSeconds"/>.</summary>
    public short[]? ZoneLowerLimits { get; private set; }

    /// <summary>Pass-through: the upper limit of each zone in bpm; null with <see cref="ZoneSeconds"/>.</summary>
    public short[]? ZoneUpperLimits { get; private set; }

    /// <summary>
    /// Pass-through: the heart rate every <see cref="HeartRateStepSeconds"/> seconds from the start, the mean of the
    /// samples of each step; a step without a valid sample is null. Null when no samples were given.
    /// </summary>
    public short?[]? HeartRate { get; private set; }

    /// <summary><see cref="Chest"/>, <see cref="Wrist"/>, or null when unknown.</summary>
    public string? HeartRateSource { get; private set; }

    /// <summary>The model of the watch without its brand (« Forerunner 265 »); null when unknown (#982, ADR 0062 section 2).</summary>
    public string? Device { get; private set; }

    /// <summary>The done session the athlete linked it to (#902); null, and set to null when that session is deleted.</summary>
    public Guid? SessionId { get; private set; }

    /// <summary>The session for which the athlete dismissed its proposal (#902): never proposed to it again.</summary>
    public Guid? DismissedSessionId { get; private set; }

    /// <summary>
    /// Links it to a done session the athlete chose (#902, ADR 0061 section 4). False, and nothing changes, when it is
    /// already linked: one session per workout. The data layer keeps one workout per session.
    /// </summary>
    public bool Link(Guid sessionId)
    {
        if (SessionId is not null)
        {
            return false;
        }

        (SessionId, DismissedSessionId) = (sessionId, null);
        return true;
    }

    /// <summary>
    /// « Dissocier » (#902): the workout goes back to the list, and is not proposed again to the session it leaves.
    /// Nothing is deleted. False when it was not linked.
    /// </summary>
    public bool Unlink()
    {
        if (SessionId is not { } session)
        {
            return false;
        }

        (SessionId, DismissedSessionId) = (null, session);
        return true;
    }

    /// <summary>« Ignorer » (#902): its proposal is not made again to that session; it stays in the list.</summary>
    public void Dismiss(Guid sessionId)
    {
        if (SessionId is null)
        {
            DismissedSessionId = sessionId;
        }
    }

    /// <summary>
    /// The sports a session can be created from (#902, ADR 0061 section 3): run, row, bike, swim and walk, by Open
    /// Wearables' type, those that have a pace (<see cref="WorkoutPace.Units"/>). No type of Open Wearables is a ski erg.
    /// </summary>
    public static readonly IReadOnlySet<string> CardioSports = new HashSet<string>(WorkoutPace.Units.Keys, StringComparer.Ordinal);

    /// <summary>Whether it is of a cardio sport, which has a distance and a pace.</summary>
    public bool IsCardio => CardioSports.Contains(Sport);

    /// <summary>Its pace (#901): only for a cardio sport with a distance.</summary>
    public WorkoutPace? Pace => WorkoutPace.Of(Sport, DistanceMeters, DurationSeconds);

    /// <summary>Its « dose cardio », Edwards' TRIMP (#901); null without the zones of the pass-through.</summary>
    public int? CardioDose => Domain.CardioDose.Of(ZoneSeconds);

    /// <summary>
    /// The source of the heart rate to use (#904, ADR 0061 section 3): the athlete's choice for their Polar workouts
    /// (<paramref name="choice"/>, <see cref="Chest"/> or <see cref="Wrist"/>) wins over the inference; without one, what
    /// was inferred when it was drawn (<see cref="Chest"/>, certain with RR intervals); and, once the absence of RR
    /// intervals is known to mean the wrist (<paramref name="noRrMeansWrist"/>, #861), <see cref="Wrist"/> for a workout
    /// whose pass-through details came. Otherwise, and for another provider's workout, null: unknown. Nothing is stored.
    /// </summary>
    public string? SourceFor(string? choice, bool noRrMeansWrist)
    {
        if (Provider != WearableRecord.Polar)
        {
            return null;
        }

        if (choice is Chest or Wrist)
        {
            return choice;
        }

        return HeartRateSource ?? (noRrMeansWrist && (HeartRate is not null || ZoneSeconds is not null) ? Wrist : null);
    }

    /// <summary>
    /// Whether the maximum heart rate is shown for a <paramref name="source"/> (#901, ADR 0061 section 3): not at the
    /// wrist, where a single artefact sets it.
    /// </summary>
    public static bool ShowsMaximum(string? source) => source != Wrist;

    /// <summary>
    /// A workout from Open Wearables' common model. A heart rate outside the plausible range, or a negative distance, is
    /// left out; the end is never before the start.
    /// </summary>
    public static Workout Receive(string provider, string sourceId, string sport, DateTimeOffset startsAt, int durationSeconds, int? averageHeartRate, int? maximumHeartRate, int? distanceMeters)
    {
        var duration = Math.Max(0, durationSeconds);
        var start = startsAt.ToUniversalTime();
        return new()
        {
            Id = Guid.NewGuid(),
            Provider = provider,
            SourceId = sourceId,
            Sport = sport.Length <= SportMaxLength ? sport : sport[..SportMaxLength],
            StartsAt = start,
            EndsAt = start.AddSeconds(duration),
            DurationSeconds = duration,
            AverageHeartRate = Plausible(averageHeartRate),
            MaximumHeartRate = Plausible(maximumHeartRate),
            DistanceMeters = distanceMeters is >= 0 ? distanceMeters : null,
        };
    }

    /// <summary>
    /// The zones of the pass-through: the seconds and the limits of zones 1 to 5. Kept only when all five are given;
    /// otherwise the workout has none.
    /// </summary>
    public void SetZones(IReadOnlyList<(int Index, int? Lower, int? Upper, int? Seconds)> zones)
    {
        var byIndex = zones.Where(z => z.Index is >= 1 and <= Zones).GroupBy(z => z.Index).ToDictionary(g => g.Key, g => g.First());
        if (byIndex.Count != Zones || byIndex.Values.Any(z => z.Seconds is not >= 0 || Plausible(z.Lower) is null || Plausible(z.Upper) is null))
        {
            (ZoneSeconds, ZoneLowerLimits, ZoneUpperLimits) = (null, null, null);
            return;
        }

        var ordered = Enumerable.Range(1, Zones).Select(i => byIndex[i]).ToList();
        ZoneSeconds = [.. ordered.Select(z => z.Seconds!.Value)];
        ZoneLowerLimits = [.. ordered.Select(z => Plausible(z.Lower)!.Value)];
        ZoneUpperLimits = [.. ordered.Select(z => Plausible(z.Upper)!.Value)];
    }

    /// <summary>Takes the zones of a workout drawn again from the same record (#935); the link to a session is kept.</summary>
    public void TakeZones(Workout drawn) =>
        (ZoneSeconds, ZoneLowerLimits, ZoneUpperLimits) = (drawn.ZoneSeconds, drawn.ZoneLowerLimits, drawn.ZoneUpperLimits);

    /// <summary>The model of the watch, when it is known.</summary>
    public void SetDevice(string? model) =>
        Device = string.IsNullOrWhiteSpace(model) ? null : model.Length <= DeviceMaxLength ? model : model[..DeviceMaxLength];

    /// <summary>
    /// Takes everything the watch gives from the same workout drawn again (#982): a value that came late, as Garmin's
    /// zones. The link to a session and the dismissed proposal are the athlete's: they stay.
    /// </summary>
    public void Redraw(Workout drawn)
    {
        (Sport, StartsAt, EndsAt, DurationSeconds) = (drawn.Sport, drawn.StartsAt, drawn.EndsAt, drawn.DurationSeconds);
        (AverageHeartRate, MaximumHeartRate, DistanceMeters, Device) = (drawn.AverageHeartRate, drawn.MaximumHeartRate, drawn.DistanceMeters, drawn.Device);
        TakeZones(drawn);
    }

    /// <summary>The heart rate samples of the pass-through, one every <paramref name="recordingRateSeconds"/> from the start.</summary>
    public void SetHeartRate(IReadOnlyList<int?> samples, int recordingRateSeconds) =>
        HeartRate = EveryStep(samples, recordingRateSeconds);

    /// <summary>The source of the heart rate, when it is known; null otherwise.</summary>
    public void SetHeartRateSource(string? source) =>
        HeartRateSource = source is Chest or Wrist ? source : null;

    /// <summary>
    /// The mean of the samples in each step of <see cref="HeartRateStepSeconds"/> seconds, rounded; null for a step
    /// without a valid sample. Null when there is no valid sample at all or the rate is unknown.
    /// </summary>
    public static short?[]? EveryStep(IReadOnlyList<int?> samples, int recordingRateSeconds)
    {
        if (recordingRateSeconds <= 0 || !samples.Any(s => Plausible(s) is not null))
        {
            return null;
        }

        // Up to the step of the last sample.
        var steps = (int)(((long)(samples.Count - 1) * recordingRateSeconds / HeartRateStepSeconds) + 1);
        var sums = new long[steps];
        var counts = new int[steps];
        for (var i = 0; i < samples.Count; i++)
        {
            if (Plausible(samples[i]) is { } value)
            {
                var step = (int)((long)i * recordingRateSeconds / HeartRateStepSeconds);
                sums[step] += value;
                counts[step]++;
            }
        }

        return [.. Enumerable.Range(0, steps).Select(s => counts[s] == 0 ? (short?)null : (short)Math.Round((double)sums[s] / counts[s], MidpointRounding.AwayFromZero))];
    }

    private static short? Plausible(int? bpm) => bpm is >= MinHeartRate and <= MaxHeartRate ? (short)bpm.Value : null;
}
