using Chalker.Domain;
using Chalker.Web.FigurePictograms;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A session done again, as the steps of a new session start with it: what <c>FilledModel</c> does, a plan of the copies of
/// its parts then <see cref="Web.Pages.Sessions.SessionSteps"/>. Null when a rule of today refuses one of them.
/// </summary>
internal sealed class FilledEntries : Subject
{
    private static readonly DateTime Now = new(2026, 12, 31, 18, 30, 0);

    private static readonly MovementChoices Choices = new(MadeUp.AllMovements, MadeUp.Movements);

    protected override IEnumerable<Case> Cases() =>
        from s in MadeUp.Sessions().Concat(SessionForms.MoreSessions()).Append((Name: "The parts out of order", Session: Shuffled()))
        let ids = s.Session.Parts.SelectMany(p => p.Movements.Select(m => m.MovementId).Concat((p as StrengthPart)?.Sets.Select(set => set.MovementId) ?? [])).ToHashSet()
        let choices = Choices.All.Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.Name, m.DefaultUnit, m.Implements, m.IsRest, figure = FigurePictogram.SymbolOf(m.Name) })
        select new Case(s.Name, new { session = s.Session, choices }, () => Again(s.Session));

    private static Session Shuffled()
    {
        var session = MadeUp.Session(Now.AddDays(-7), MadeUp.FreeForm("Footing"), MadeUp.Rest("1:30"), MadeUp.Renfo("2", MadeUp.Line("Burpee", "10")));
        session.Parts.Reverse();
        return session;
    }

    private static object? Again(Session source)
    {
        var fields = source.Parts.OrderBy(p => p.Position).Select(PartForm.CopyOf).Select(p => p.ToFields(Choices));
        var (input, _) = SessionInput.Validate(Now.AddDays(1), null, [.. fields], Now, planned: true, canPlan: true, MadeUp.Benchmarks);
        // The fields that the form of the site posts are left out: the app keeps the part.
        return input is null ? null : Web.Pages.Sessions.SessionSteps.Of(Session.Create(input, MadeUp.Created), Choices, _ => ("", false), part => part.BenchmarkKey)?.Select(part => part with { Fields = [] });
    }
}
