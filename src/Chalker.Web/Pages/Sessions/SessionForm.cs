using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One part of the session form, bound as <c>Parts[i].*</c>, with every value as typed.</summary>
public sealed class PartForm
{
    /// <summary>The part types in the order the type list offers them, with their form value.</summary>
    public static readonly IReadOnlyList<(PartType Type, string Value)> Types =
    [
        (PartType.FreeForm, "free_form"),
        (PartType.Amrap, "amrap"),
        (PartType.ForTime, "for_time"),
    ];

    public string Type { get; set; } = "free_form";

    public string? Description { get; set; }

    public string? DurationMin { get; set; }

    public string? DurationSec { get; set; }

    public string? Rounds { get; set; } = "0";

    public string? ExtraReps { get; set; } = "0";

    public string? CapMin { get; set; }

    public string? CapSec { get; set; }

    /// <summary><c>finished</c> or <c>capped</c>; a new For Time part starts as finished.</summary>
    public string? Outcome { get; set; } = "finished";

    public string? TimeMin { get; set; }

    public string? TimeSec { get; set; }

    public string? RepsAtCap { get; set; }

    /// <summary>An unknown value is a Free-form part, the type a new part starts with.</summary>
    public PartType PartType => Types.FirstOrDefault(t => t.Value == Type) is { Value: not null } known ? known.Type : PartType.FreeForm;

    public PartFields ToFields() => new(
        PartType,
        Description,
        DurationMin,
        DurationSec,
        Rounds,
        ExtraReps,
        CapMin,
        CapSec,
        Outcome switch { "finished" => ForTimeOutcome.Finished, "capped" => ForTimeOutcome.Capped, _ => null },
        TimeMin,
        TimeSec,
        RepsAtCap);
}

/// <summary>What the session form needs to show one part: its values, its 0-based index and its errors.</summary>
public sealed record PartFormView(PartForm Part, int Index, IReadOnlyList<SessionError> Errors)
{
    /// <summary>The prefix of the part's element ids: <c>p1</c> for the first part.</summary>
    public string Id => $"p{Index + 1}";

    public string Name => $"Parts[{Index}]";

    /// <summary>The id of the element an error points at, without the part prefix.</summary>
    public static string FieldOf(SessionError error) => error switch
    {
        SessionError.DurationRequired or SessionError.DurationInvalid or SessionError.DurationOutOfRange => "dur-min",
        SessionError.RoundsInvalid or SessionError.ScoreRequired => "rounds",
        SessionError.ExtraRepsInvalid => "reps",
        SessionError.CapInvalid or SessionError.CapOutOfRange or SessionError.CappedWithoutCap => "cap-min",
        SessionError.OutcomeRequired => "out-finished",
        SessionError.TimeRequired or SessionError.TimeInvalid or SessionError.TimeOutOfRange or SessionError.TimeOverCap => "time-min",
        SessionError.RepsAtCapRequired or SessionError.RepsAtCapInvalid => "capreps",
        _ => "desc",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => FieldOf(e) == field).Cast<SessionError?>().FirstOrDefault();
}

/// <summary>A minutes:seconds input pair of a part: <c>dur</c>, <c>cap</c> or <c>time</c>.</summary>
public sealed record DurationField(string Id, string Name, string Key, string? Minutes, string? Seconds, bool Optional, SessionError? Error)
{
    /// <summary>The bound property prefix: <c>DurationMin</c>, <c>CapMin</c>, <c>TimeMin</c> and their <c>Sec</c>.</summary>
    public string Property => Key switch
    {
        "cap" => "Cap",
        "time" => "Time",
        _ => "Duration",
    };

    /// <summary>The resource key prefix of its label and hint: <c>Field.Duration</c>, <c>Field.Cap</c>, <c>Field.Time</c>.</summary>
    public string Text => Key switch
    {
        "cap" => "Field.Cap",
        "time" => "Field.Time",
        _ => "Field.Duration",
    };
}
