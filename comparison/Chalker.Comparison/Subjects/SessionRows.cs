using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>What a card of the list works out from its session, <see cref="IndexModel.Row"/>, and how many the list shows.</summary>
internal sealed class SessionRows : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session, new(2026, 12, 10));
        }

        foreach (var today in new DateOnly[] { new(2026, 12, 9), new(2026, 12, 10), new(2026, 12, 11), new(2026, 12, 12) })
        {
            yield return Of($"Not rated, seen on {today:yyyy-MM-dd}", Footing(), today);
            yield return Of($"Planned, seen on {today:yyyy-MM-dd}", MadeUp.Plan(At, MadeUp.FreeForm("Footing")), today);
        }

        var rated = Footing();
        rated.Rate(7, MadeUp.Created);
        yield return Of("Rated on its day, without a duration", rated, new(2026, 12, 10));
        yield return Of("Rated, with the duration of its workout", rated, new(2026, 12, 10), MadeUpWorkouts.Full());
        yield return Of("Not rated, with a workout", Footing(), new(2026, 12, 10), MadeUpWorkouts.Full());
        var run = Footing();
        run.Rate(5, MadeUp.Created);
        run.TimeRun(1834, MadeUp.Created);
        yield return Of("The duration of its run", run, new(2026, 12, 10));
        yield return Of("The duration of its workout before that of its run", run, new(2026, 12, 10), MadeUpWorkouts.Full());
        var typed = Footing();
        typed.Rate(5, MadeUp.Created);
        typed.TypeDuration(3900, MadeUp.Created);
        yield return Of("The duration typed before that of its workout", typed, new(2026, 12, 10), MadeUpWorkouts.Full());

        int[] rows = [1, 19, 20, 21, 40, 41, 600];
        yield return new("The rows of the pages that hold some", new { rows }, () => rows.Select(IndexModel.Pages));
    }

    private static Session Footing() => MadeUp.Session(At, MadeUp.FreeForm("Footing"));

    private static Case Of(string name, Session session, DateOnly today, Workout? watch = null) => new(name, new { session, today, watch }, () =>
    {
        var parts = session.Parts.OrderBy(p => p.Position).ToList();
        var lifts = session.PlannedLifts.Select(id => MadeUp.AllMovements.Single(m => m.Id == id).Name).ToList();
        var row = new IndexModel.Row(session.Id, session.PerformedOn, session.PerformedAt, session.Notes, parts, null, new Dictionary<Guid, LiftMaxView>(), session.IsPlanned, session.PlannedSkills, lifts, session.Rpe, "",
            DurationSeconds: session.DurationSeconds, DurationSource: session.DurationSource, Watch: watch);
        var words = SessionTextData.Words(warmups: true);
        return new
        {
            // Detail.cshtml and _SessionCard.cshtml.
            name = string.Join(" + ", words.Names(row.PlannedSkills, row.PlannedLifts, row.Parts, words.Title)),
            asksRating = row.AsksRating(today),
            isDue = row.IsDue(today),
            row.Duration,
            row.Load,
        };
    });
}
