using Chalker.Domain;

namespace Chalker.Web.Pages.Prs;

/// <summary>What the record and edit forms share (#28, #40): the values as typed, today, and the errors.</summary>
internal sealed record RecordForm(int? Reps, string? Load, DateOnly? Date, string? Note, DateOnly Today, IReadOnlyList<RepMaxError> Errors)
{
    /// <summary>The id of the field an error belongs to, for the summary links and the messages under the fields.</summary>
    public static string FieldOf(RepMaxError error) => error switch
    {
        RepMaxError.LiftRequired => "lift",
        RepMaxError.RepsRequired => "reps-1",
        RepMaxError.LoadRequired or RepMaxError.LoadNotANumber or RepMaxError.LoadTooPrecise or RepMaxError.LoadOutOfRange => "load",
        RepMaxError.DateRequired or RepMaxError.DateInFuture => "date",
        _ => "note",
    };

    public RepMaxError? ErrorFor(string field) => Errors.Where(e => FieldOf(e) == field).Cast<RepMaxError?>().FirstOrDefault();
}
