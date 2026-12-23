using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The 1RM of the lifts of a session on its date, of its lines and its Force sets, and its sets marked as a PR:
/// <see cref="Web.Pages.Sessions.SessionMaxes"/>.
/// </summary>
internal sealed class SessionMaxes : Subject
{
    private static readonly Movement[] Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift)];

    protected override IEnumerable<Case> Cases()
    {
        var evening = new DateTime(2026, 12, 10, 18, 30, 0);
        var session = MadeUp.Session(evening,
            MadeUp.Force("Back squat", ("5", "100")),
            MadeUp.Renfo("3", MadeUp.Line("Clean", "5", ("kg", "60")), MadeUp.Line("Pendlay row", "10", ("kg", "50")), MadeUp.Line("Back squat", "5", ("kg", "80"))),
            MadeUp.Amrap("10", "5", "0", MadeUp.Line("Deadlift", "5", ("kg", "100")), MadeUp.Line("Hang clean", "5", ("kg", "50"))));
        yield return Of("No record", session);
        yield return Of("Its own records, and one converted", session, Record("Back squat", 5, 100, 0), Record("Power clean", 3, 80, 10), Record("Deadlift", 1, 150, 3), Record("Deadlift", 1, 160, -1), Record("Bench press", 1, 90, 5));
        yield return Of("A record it made", session, Record("Back squat", 5, 100, 0, session), Record("Clean", 5, 60, 0, session));
        yield return Of("A record of the next day only", session, Record("Back squat", 1, 100, -1));
        foreach (var (name, made) in MadeUp.Sessions().Where(s => s.Name is "Every type of part" or "In any order"))
        {
            yield return Of("Ready-made: " + name, made, Record("Back squat", 5, 100, 40), Record("Clean", 1, 82.5m, 40));
        }
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo, Session? session = null) =>
        RepMaxRecord.Create(MadeUp.Lift(lift).Id, new(reps, loadKg, new DateOnly(2026, 12, 10).AddDays(-daysAgo), null), MadeUp.Created, session?.Id);

    private static Case Of(string name, Session session, params RepMaxRecord[] records) => new(name, new { session, records }, () =>
    {
        var maxes = new Web.Pages.Sessions.SessionMaxes(records, Lifts, MadeUp.Movements);
        return new
        {
            of = Views(maxes.Of(session.Parts, session.PerformedOn)),
            ofAll = Views(maxes.OfAll(session.PerformedOn)),
            prSets = maxes.PrSets(session),
        };
    });

    private static Dictionary<Guid, object> Views(IReadOnlyDictionary<Guid, LiftMaxView> maxes) => maxes.ToDictionary(m => m.Key, object (m) => new { m.Value.Max, m.Value.ConvertedFrom });
}
