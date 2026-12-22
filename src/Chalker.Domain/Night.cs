namespace Chalker.Domain;

/// <summary>
/// A night of sleep recorded by a watch, drawn from the raw archive (<see cref="WearableRecord"/>) into what Chalker's
/// bands use (#907, ADR 0061 sections 2 and 5): one row per athlete, provider and date of waking up in the athlete's
/// zone. It holds what Open Wearables' common model gives and names no provider. A night is redrawn when its archived
/// row is replaced, so a value that arrives late is picked up. Naps are not nights.
/// </summary>
public sealed class Night
{
    /// <summary>For EF Core, which reads the properties.</summary>
    private Night()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the athlete it is drawn for (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    /// <summary>Where it comes from, as <see cref="WearableRecord.Provider"/>.</summary>
    public string Provider { get; private set; } = "";

    /// <summary>The day the athlete woke up, in the athlete's zone.</summary>
    public DateOnly WakeDate { get; private set; }

    /// <summary>The archived sleep sessions it is drawn from (<see cref="WearableRecord.SourceId"/>): several for a split night.</summary>
    public string[] SourceIds { get; private set; } = [];

    /// <summary>When the athlete fell asleep: the first session's start.</summary>
    public DateTimeOffset StartsAt { get; private set; }

    /// <summary>When the athlete woke up: the last session's end.</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>The sleep as the provider measured it, the sum of the sessions of a split night.</summary>
    public int DurationSeconds { get; private set; }

    /// <summary>Mean RMSSD in ms over the sleep periods, or the provider's own for the night (Polar's Nightly Recharge, #955); null when neither gives one.</summary>
    public double? MeanRmssd { get; private set; }

    /// <summary>Mean heart rate in bpm over the sleep periods, or the provider's own for the night; null when neither gives one.</summary>
    public double? MeanHeartRate { get; private set; }

    public static Night Draw(string provider, DateOnly wakeDate, IReadOnlyCollection<string> sourceIds, DateTimeOffset startsAt, DateTimeOffset endsAt, int durationSeconds, double? meanRmssd, double? meanHeartRate)
    {
        var night = new Night { Id = Guid.NewGuid(), Provider = provider, WakeDate = wakeDate };
        night.Redraw(sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate);
        return night;
    }

    /// <summary>Drawn again from the archive: what it says now takes the place of what was drawn.</summary>
    public void Redraw(IReadOnlyCollection<string> sourceIds, DateTimeOffset startsAt, DateTimeOffset endsAt, int durationSeconds, double? meanRmssd, double? meanHeartRate)
    {
        SourceIds = [.. sourceIds.Order(StringComparer.Ordinal)];
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        DurationSeconds = Math.Max(0, durationSeconds);
        MeanRmssd = meanRmssd is > 0 && double.IsFinite(meanRmssd.Value) ? meanRmssd : null;
        MeanHeartRate = meanHeartRate is >= Workout.MinHeartRate and <= Workout.MaxHeartRate ? meanHeartRate : null;
    }
}
