using System.Reflection;
using Chalker.Domain;
using Map = Chalker.Web.Pages.Sessions.SessionMap;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The muscles of a session on the site, its efforts taken from the athlete's records: <see cref="Map"/>. Only its
/// loading reads the database; its constructor, which is private, takes what was read.
/// </summary>
internal sealed class SessionMap : Subject
{
    private static readonly DateTime At = new(2026, 12, 12, 18, 30, 0);
    private static readonly DateOnly Day = DateOnly.FromDateTime(At);

    protected override IEnumerable<Case> Cases()
    {
        RepMaxRecord[] records =
        [
            Record("Back squat", 1, 150, 40), Record("Clean", 3, 110, 50), Record("Bench press", 5, 100, 60), Record("Thruster", 1, 90, 20),
            Record("Deadlift", 1, 140, 12), Record("Snatch", 1, 70, 90),
        ];
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, [.. session.Parts], session.PerformedOn, records);
        }

        yield return Of("Without a record every set counts in full", Squats("40", "60", "100"));
        yield return Of("Sets of each factor", Squats("60", "80", "85", "100", "120", "150"), Record("Back squat", 1, 150, 40));
        yield return Of("A set without a load, against a record", Squats("0"), Record("Back squat", 1, 150, 40));
        yield return Of("A record of the day counts, one of the day after does not", Squats("85"), Record("Back squat", 1, 90, 0), Record("Back squat", 1, 200, -1));
        yield return Of("A record of the day after only", Squats("40"), Record("Back squat", 1, 200, -1));
        yield return Of("A record of a related lift is converted", Squats("60"), Record("Front squat", 1, 130, 10));
        yield return Of("A record of a lift of another family is not", Squats("60"), Record("Bench press", 1, 130, 10));
        yield return Of("Loaded lines of a Renfo: a lift, one without reps, a movement that is not a lift", [.. Parts(MadeUp.Renfo("3",
            MadeUp.Line("Back squat", "5", ("kg", "60")), MadeUp.Line("Back squat", null, ("kg", "60"), ("s", "30")), MadeUp.Line("Back squat", "5"), MadeUp.Line("Wall ball", "20", ("kg", "9"))))], Day,
            [Record("Back squat", 1, 150, 40), MadeUp.Record(MadeUp.Movement("Wall ball"), 1, 100, Day)]);
        yield return Of("A WOD with a light bar and a heavy one", [.. Parts(MadeUp.Amrap("12", "3", "0", MadeUp.Line("Deadlift", "10", ("kg", "60")), MadeUp.Line("Deadlift", "3", ("kg", "130")), MadeUp.Line("Push-up", "10")))], Day,
            [Record("Deadlift", 1, 140, 12)]);

        var warm = Parts(MadeUp.Force("Back squat") with { Sets = [new("5", "60", Warmup: true), new("5", "130")] }, MadeUp.Renfo("2", MadeUp.Line("Air squat", "10")) with { Warmup = true }).ToArray();
        yield return Of("Warm-ups left out", warm, Day, []);
        yield return Of("Warm-ups counted when the feature is off", warm, Day, [], withWarmups: false);

        // Under a seeded name, one that the seed has not completed: no level, and no rest either.
        var parts = Parts(MadeUp.Amrap("12", "3", "0", MadeUp.Line("Pull-up", "10"), MadeUp.Line("Push-up", "10"))).ToArray();
        yield return Of("A movement that an athlete added under a seeded name", parts, Day, [], added: [Added("Pull-up", completed: false)]);
        yield return Of("The same, once the seed has completed it", parts, Day, [], added: [Added("Pull-up", completed: true)]);
    }

    private static PartFields Squats(params string[] loads) => MadeUp.Force("Back squat", [.. loads.Select(load => ("5", load))]);

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Day.AddDays(-daysAgo));

    private static Movement Added(string name, bool completed)
    {
        var movement = MadeUp.WithId(Movement.AddedBy(MadeUp.Id("The athlete who added a movement"), name, false, MadeUp.Created), name);
        if (completed)
        {
            movement.Complete(MadeUp.Created.AddDays(30));
        }

        return movement;
    }

    private static List<SessionPart> Parts(params PartFields[] parts) => MadeUp.Session(At, parts).Parts;

    private static Case Of(string name, PartFields part, params RepMaxRecord[] records) => Of(name, [.. Parts(part)], Day, records);

    /// <param name="added">Movements that take the place of the made-up ones with the same id.</param>
    private static Case Of(string name, SessionPart[] parts, DateOnly performedOn, RepMaxRecord[] records, bool withWarmups = true, params Movement[] added)
    {
        List<Movement> movements = [.. MadeUp.AllMovements.Where(m => added.All(a => a.Id != m.Id)), .. added];
        var map = (Map)typeof(Map).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single().Invoke([MadeUp.Movements, movements, records.ToList(), withWarmups]);
        var used = parts.SelectMany(p => p.Movements.Select(m => m.MovementId).Concat((p as StrengthPart)?.Sets.Select(s => s.MovementId) ?? [])).Distinct().ToList();
        var lifts = movements.Where(m => m.IsLift).ToList();
        return new(
            name,
            new
            {
                parts,
                performedOn,
                records,
                withWarmups,
                added,
                ratios = lifts.Where(l => used.Contains(l.Id)).ToDictionary(l => l.Id, l => MadeUp.Movements.RatiosFor(l, lifts)),
                muscles = MovementCatalogue.Muscles,
            },
            () => new
            {
                levels = map.Of(parts, performedOn),
                scores = map.Scores(parts, performedOn),
                work = map.Work(parts, performedOn),
                movements = used.Select(id => new { id, levels = map.LevelsOf(id) }),
            });
    }
}
