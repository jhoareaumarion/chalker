namespace Chalker.Domain;

/// <summary>
/// A workout or a night received from a provider through Open Wearables, kept raw as it arrived (#877, ADR 0058): Polar
/// gives only 30 days of workouts and 28 of nights, Open Wearables drops a workout's zones and samples, and disconnecting
/// deletes the provider's data there. It is never shown: its workouts are drawn into <see cref="Workout"/> (#898, ADR 0061).
/// </summary>
public sealed class WearableRecord
{
    public const string Polar = "polar";

    public const string Garmin = "garmin";

    public const string Workout = "workout";

    public const string Night = "night";

    /// <summary>The longest identifier kept: Polar's are short hashes, Open Wearables' are UUIDs.</summary>
    public const int SourceIdMaxLength = 64;

    /// <summary>For EF Core, which reads the properties.</summary>
    private WearableRecord()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the athlete it is read for (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    /// <summary>Where it comes from: <see cref="Polar"/> or <see cref="Garmin"/>.</summary>
    public string Provider { get; private set; } = "";

    /// <summary><see cref="Workout"/> or <see cref="Night"/>.</summary>
    public string Kind { get; private set; } = "";

    /// <summary>Its identifier at the source: Polar's for a Polar workout, Open Wearables' otherwise.</summary>
    public string SourceId { get; private set; } = "";

    /// <summary>When the workout or the night started.</summary>
    public DateTimeOffset StartsAt { get; private set; }

    /// <summary>When it was last read.</summary>
    public DateTimeOffset FetchedAt { get; private set; }

    /// <summary>The JSON as received, without a route.</summary>
    public string Data { get; private set; } = "";

    public static WearableRecord Receive(string provider, string kind, string sourceId, DateTimeOffset startsAt, string data, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        Provider = provider,
        Kind = kind,
        SourceId = sourceId,
        StartsAt = startsAt.ToUniversalTime(),
        FetchedAt = now.ToUniversalTime(),
        Data = data,
    };

    /// <summary>Read again: what arrived now takes the place of what was kept.</summary>
    public void Replace(DateTimeOffset startsAt, string data, DateTimeOffset now)
    {
        StartsAt = startsAt.ToUniversalTime();
        Data = data;
        FetchedAt = now.ToUniversalTime();
    }
}
