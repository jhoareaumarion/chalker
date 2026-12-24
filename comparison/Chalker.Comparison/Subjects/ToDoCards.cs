using Chalker.Domain;
using Chalker.Web.Pages;

namespace Chalker.Comparison.Subjects;

/// <summary>The line of movements of a plan on the home page: <see cref="ToDoCard.Movements"/>.</summary>
internal sealed class ToDoCards : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session.Parts);
        }

        var at = new DateTime(2026, 12, 23, 18, 0, 0);
        var renfo = MadeUp.Renfo("3", MadeUp.Line("Pull-up", "10"), MadeUp.Line("Push-up", "10"));
        yield return Of("No part", []);
        yield return Of("A movement twice, lifts first", MadeUp.Plan(at, renfo, MadeUp.Force("Back squat", ("5", "100")), MadeUp.Renfo("2", MadeUp.Line("Pull-up", "8"), MadeUp.Line("Back squat", "8"))).Parts);
        yield return Of("Three names, none left over", MadeUp.Plan(at, renfo, MadeUp.Force("Deadlift", ("3", "120"))).Parts);
        yield return Of("Two names left over", MadeUp.Plan(at, MadeUp.Force("Deadlift", ("3", "120")), renfo, MadeUp.Amrap("10", null, null, MadeUp.Line("Air squat", "15"), MadeUp.Line("Sit-up", "20"))).Parts);
    }

    private static Case Of(string name, IEnumerable<SessionPart> parts)
    {
        var ordered = parts.OrderBy(p => p.Position).ToList();
        return new(name, new { parts = ordered }, () =>
        {
            var (names, more) = ToDoCard.Movements(ordered);
            return new { names, more };
        });
    }
}
