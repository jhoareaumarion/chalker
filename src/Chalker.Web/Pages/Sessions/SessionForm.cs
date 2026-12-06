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
        (PartType.Emom, "emom"),
    ];

    /// <summary>The order of the "add a part" buttons: the scored types first, as in the mockups.</summary>
    public static readonly IReadOnlyList<(PartType Type, string Value)> AddOrder = [.. Types.Skip(1), Types[0]];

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

    /// <summary>The length of an EMOM interval in seconds; 60 by default (#33).</summary>
    public string? IntervalSeconds { get; set; } = "60";

    public string? IntervalCount { get; set; }

    /// <summary><c>all</c> or <c>failed</c>; nothing is chosen for a new EMOM part.</summary>
    public string? Result { get; set; }

    public string? IntervalsCompleted { get; set; }

    public string? Load { get; set; }

    /// <summary>The EMOM total as m:ss when the length and count typed are valid, else null.</summary>
    public string? EmomTotal =>
        int.TryParse(IntervalSeconds, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var length) && length is >= 10 and <= 600
        && int.TryParse(IntervalCount, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count is >= 1 and <= 120
            ? PartText.Duration(length * count)
            : null;

    /// <summary>The largest number of intervals held on a failed EMOM, when the count typed is valid.</summary>
    public int? MaxCompleted =>
        int.TryParse(IntervalCount, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count is >= 1 and <= 120 ? count - 1 : null;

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
        RepsAtCap,
        IntervalSeconds,
        IntervalCount,
        Result switch { "all" => true, "failed" => false, _ => null },
        IntervalsCompleted,
        Load);
}

/// <summary>What the session form needs to show one part: its values, its 0-based index, the number of parts and its errors.</summary>
public sealed record PartFormView(PartForm Part, int Index, int Count, IReadOnlyList<SessionError> Errors)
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
        SessionError.IntervalLengthRequired or SessionError.IntervalLengthInvalid => "len",
        SessionError.IntervalCountRequired or SessionError.IntervalCountInvalid => "count",
        SessionError.ResultRequired => "res-all",
        SessionError.IntervalsCompletedRequired or SessionError.IntervalsCompletedInvalid => "done",
        SessionError.LoadNotANumber or SessionError.LoadTooPrecise or SessionError.LoadOutOfRange => "load",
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

/// <summary>
/// The structural buttons of the session form (#38), each a round trip that returns the same form: <c>add-amrap</c>
/// adds a part of that type at the end, <c>up-2</c> and <c>down-2</c> move part 2, <c>remove-2</c> removes it, and
/// <c>type-2</c> only re-renders part 2 with the type chosen in its list. Part numbers are 1-based, as on screen.
/// An action that cannot apply (moving the first part up, removing the only part, an eleventh part) does nothing.
/// </summary>
public static class PartActions
{
    public static void Apply(List<PartForm> parts, string action)
    {
        var dash = action.LastIndexOf('-');
        if (dash < 0)
        {
            return;
        }

        var verb = action[..dash];
        var argument = action[(dash + 1)..];
        if (verb == "add")
        {
            if (parts.Count < SessionInput.MaxParts && PartForm.Types.Any(t => t.Value == argument))
            {
                parts.Add(new PartForm { Type = argument });
            }

            return;
        }

        if (!int.TryParse(argument, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) || number < 1 || number > parts.Count)
        {
            return;
        }

        var index = number - 1;
        switch (verb)
        {
            case "up" when index > 0:
                (parts[index - 1], parts[index]) = (parts[index], parts[index - 1]);
                break;
            case "down" when index < parts.Count - 1:
                (parts[index + 1], parts[index]) = (parts[index], parts[index + 1]);
                break;
            case "remove" when parts.Count > 1:
                parts.RemoveAt(index);
                break;
        }
    }
}
