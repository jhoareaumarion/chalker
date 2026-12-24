using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>
/// How each row is written in the export: with the names and forms of the types of the app (<c>app/src/rules/</c>), and
/// only the columns named here. Whose row it is, and what the app does not keep, is never written.
/// </summary>
internal static class AppExportRows
{
    // The text goes to the app as application/json, never into a page: only what JSON needs is escaped.
    public static readonly JsonWriterOptions Writer = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = Writer.Encoder,
        Converters =
        {
            new DecimalText(),
            new InstantText(),
            new TimeText(),
            // "firstRep", "calPerHour", "rx": the values of the types of the app.
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
        },
    };

    /// <summary>The settings.</summary>
    public static object Of(Athlete a) => new
    {
        a.SkillsetOrder,
        a.DefaultBoxCm,
        a.DefaultDumbbellKg,
        a.DefaultKettlebellKg,
        a.CountdownSeconds,
        a.PartRestSeconds,
        a.WeeklyTarget,
        a.BarKg,
        a.Sex,
        a.HeightCm,
        a.ShowsWeightWithPrs,
        a.PolarSensor,
        a.GarminSensor,
    };

    /// <summary>
    /// Of a movement another athlete added, nothing says whose it is: when the seed took it in, and what its author was told
    /// of it, is the author's alone.
    /// </summary>
    public static object Of(Movement m, Guid athlete)
    {
        var mine = m.CreatedByAthleteId == athlete;
        return new
        {
            m.Id,
            m.Name,
            m.NameKey,
            m.IsLift,
            AddedByMe = mine,
            m.CreatedAt,
            CompletedAt = mine ? m.CompletedAt : null,
            CompletionNotifiedAt = mine ? m.CompletionNotifiedAt : null,
            CompletionSeenAt = mine ? m.CompletionSeenAt : null,
        };
    }

    public static object Of(Session s) => new
    {
        s.Id,
        s.PerformedOn,
        s.PerformedAt,
        s.Notes,
        s.Rpe,
        s.DurationSeconds,
        s.DurationSource,
        s.CreatedAt,
        s.UpdatedAt,
        s.IsPlanned,
        s.PlannedSkills,
        s.AreaKey,
        s.PlannedLifts,
        s.RemindedBeforeAt,
        s.RemindedAfterAt,
        PlannedSets = s.PlannedSets.OrderBy(p => p.Position).Select(p => new
        {
            p.Id,
            p.Position,
            p.MovementId,
            p.Reps,
            p.LoadKg,
            p.Pair,
            p.Seconds,
            p.HeldSeconds,
            p.IsWarmup,
        }),
        Parts = s.Parts.OrderBy(p => p.Position).Select(Of),
    };

    public static object Of(RepMaxRecord r) => new
    {
        r.Id,
        r.MovementId,
        r.SessionId,
        r.Reps,
        r.LoadKg,
        r.PerformedOn,
        r.Note,
        r.NotifiedAt,
        r.CreatedAt,
        r.UpdatedAt,
    };

    public static object Of(PrAttemptDismissal d) => new { d.Id, d.MovementId, d.Reps, d.EstimateKg, d.CreatedAt };

    public static object Of(SkillAchievement a) => new { a.Id, a.SkillKey, a.Level, a.AchievedOn, a.Note, a.CreatedAt, a.UpdatedAt };

    public static object Of(BodyWeight w) => new
    {
        w.Id,
        w.WeightKg,
        w.Source,
        w.SourceAt,
        w.FatMassKg,
        w.MuscleMassKg,
        w.MeasuredOn,
        w.MeasuredAt,
        w.CreatedAt,
        w.UpdatedAt,
    };

    public static object Of(Workout w) => new
    {
        w.Id,
        w.Provider,
        w.SourceId,
        w.Sport,
        w.StartsAt,
        w.EndsAt,
        w.DurationSeconds,
        w.AverageHeartRate,
        w.MaximumHeartRate,
        w.DistanceMeters,
        w.ZoneSeconds,
        w.ZoneLowerLimits,
        w.ZoneUpperLimits,
        w.HeartRate,
        w.HeartRateSource,
        w.Device,
        w.SessionId,
        w.DismissedSessionId,
    };

    public static object Of(Night n) => new
    {
        n.Id,
        n.Provider,
        n.WakeDate,
        n.SourceIds,
        n.StartsAt,
        n.EndsAt,
        n.DurationSeconds,
        n.MeanRmssd,
        n.MeanHeartRate,
    };

    /// <param name="wearablesUser">The athlete's user in Open Wearables, which its answers may quote.</param>
    public static object Of(WearableRecord r, Guid? wearablesUser) => new
    {
        r.Id,
        r.Provider,
        r.Kind,
        r.SourceId,
        r.StartsAt,
        r.FetchedAt,
        Data = wearablesUser is { } user ? Without(r.Data, user) : r.Data,
    };

    /// <summary>The JSON with an empty text wherever it quoted the identifier.</summary>
    private static string Without(string data, Guid id) =>
        data.Replace(id.ToString("D"), "", StringComparison.OrdinalIgnoreCase).Replace(id.ToString("N"), "", StringComparison.OrdinalIgnoreCase);

    /// <summary>A part has what every part has, then what its type has.</summary>
    private static Dictionary<string, object?> Of(SessionPart part)
    {
        var row = new Dictionary<string, object?>
        {
            ["id"] = part.Id,
            ["type"] = TypeOf(part),
            ["position"] = part.Position,
            ["description"] = part.Description,
            ["sourceKind"] = part.SourceKind,
            ["times"] = part.Times,
            ["blockRounds"] = part.BlockRounds,
            ["isWarmup"] = part.IsWarmup,
            ["sourceText"] = part.SourceText,
            ["benchmarkKey"] = part.BenchmarkKey,
            ["benchmarkVersion"] = part.BenchmarkVersion,
        };
        switch (part)
        {
            case RestPart rest:
                row["restSeconds"] = rest.RestSeconds;
                break;
            case AmrapPart amrap:
                row["durationSeconds"] = amrap.DurationSeconds;
                row["rounds"] = amrap.Rounds;
                row["extraReps"] = amrap.ExtraReps;
                row["lastRoundReps"] = amrap.LastRoundReps;
                break;
            case ForTimePart forTime:
                row["timeCapSeconds"] = forTime.TimeCapSeconds;
                row["outcome"] = forTime.Outcome;
                row["timeSeconds"] = forTime.TimeSeconds;
                row["repsMissing"] = forTime.RepsMissing;
                row["repsAtCap"] = forTime.RepsAtCap;
                break;
            case EmomPart emom:
                row["intervalSeconds"] = emom.IntervalSeconds;
                row["intervalCount"] = emom.IntervalCount;
                row["totalReps"] = emom.TotalReps;
                break;
            case StrengthPart strength:
                row["firstPrSearch"] = strength.FirstPrSearch;
                row["capSeconds"] = strength.CapSeconds;
                row["note"] = strength.Note;
                row["sets"] = strength.Sets.OrderBy(s => s.Position).Select(s => new
                {
                    s.Id,
                    s.IsWarmup,
                    s.Position,
                    s.MovementId,
                    s.Reps,
                    s.LoadKg,
                    s.PrDeclined,
                    s.Failed,
                    s.RepsInReserve,
                    s.PrescribedPercent,
                });
                break;
        }

        row["movements"] = part.Movements.OrderBy(m => m.Position).ThenBy(m => m.SetPosition).Select(m => new
        {
            m.Id,
            m.Position,
            m.SetPosition,
            m.MovementId,
            m.IsWarmup,
            m.IsBuyIn,
            m.IntervalSeconds,
            m.Block,
            m.Reps,
            m.PrDeclined,
            m.RestSeconds,
            Quantities = m.Quantities.Select(q => new { q.Id, q.Unit, q.Value, q.Pair }),
        });
        return row;
    }

    private static string TypeOf(SessionPart part) => part switch
    {
        FreeFormPart => "free_form",
        AccessoryPart => "accessory",
        RestPart => "rest",
        AmrapPart => "amrap",
        ForTimePart => "for_time",
        EmomPart => "emom",
        StrengthPart => "strength",
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    /// <summary>"102.5": a JSON number would not keep it exactly in the app.</summary>
    private sealed class DecimalText : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("0.############################", CultureInfo.InvariantCulture));
    }

    /// <summary>In UTC and to the millisecond, the only form the database of the app takes. What is below is cut, as JavaScript does.</summary>
    private sealed class InstantText : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
    }

    /// <summary>"18:30:00", without the fraction that the clock of a weigh-in may have.</summary>
    private sealed class TimeText : JsonConverter<TimeOnly>
    {
        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
    }
}
