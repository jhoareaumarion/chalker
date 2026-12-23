using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A saved session opened one step at a time and saved again untouched. In the C# the form of each part is made from the
/// part itself; in the app it is made from the steps, by the rules of steps.js: both give the same parts.
/// </summary>
internal sealed class StepsForms : Subject
{
    private static readonly MovementChoices Choices = new(AllMovements, Movements);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in Sessions().Concat(SessionForms.MoreSessions()))
        {
            var at = session.PerformedOn.ToDateTime(session.PerformedAt);
            var kept = session.Parts.Where(p => !IsLost(p)).OrderBy(p => p.Position).ToList();
            yield return new(name, new { session, positions = kept.Select(p => p.Position) }, () =>
            {
                var forms = kept.Select(PartForm.From);
                var (value, errors) = SessionInput.Validate(at, session.Notes, [.. forms.Select(f => f.ToFields(Choices))], at, session.IsPlanned, benchmarks: Benchmarks);
                return new { value, errors };
            });
        }
    }

    /// <summary>
    /// What steps.js does not post again as it was, once a page of the part is changed: the count of a Force part and of a
    /// Renfo in words, and a height off the list. The site then sends a part that was not touched as it was read.
    /// </summary>
    private static bool IsLost(SessionPart part) =>
        (part is StrengthPart && part.Times > 1) || (part is AccessoryPart && part.Movements.Count == 0 && part.Times > 1) || part.Movements.Any(m => m.Quantities.Any(q => q is { Unit: QuantityUnit.Cm, Value: 55m }));
}
