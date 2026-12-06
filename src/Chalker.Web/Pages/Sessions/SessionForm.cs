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
    ];

    public string Type { get; set; } = "free_form";

    public string? Description { get; set; }

    public string? DurationMin { get; set; }

    public string? DurationSec { get; set; }

    public string? Rounds { get; set; } = "0";

    public string? ExtraReps { get; set; } = "0";

    /// <summary>An unknown value is a Free-form part, the type a new part starts with.</summary>
    public PartType PartType => Types.FirstOrDefault(t => t.Value == Type) is { Value: not null } known ? known.Type : PartType.FreeForm;

    public PartFields ToFields() => new(PartType, Description, DurationMin, DurationSec, Rounds, ExtraReps);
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
        _ => "desc",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => FieldOf(e) == field).Cast<SessionError?>().FirstOrDefault();
}
