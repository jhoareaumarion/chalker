using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The sets of a lift for a PR attempt, as proposed then as the athlete changed them (ADR 0045, ADR 0056):
/// <see cref="Domain.PrAttempts"/>.
/// </summary>
internal sealed class PrAttempts : Subject
{
    private static readonly Movement[] Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift)];
    private static readonly DateOnly Today = new(2026, 12, 12);

    private sealed record Set(int Reps, decimal LoadKg, bool Warmup);

    private sealed record Change(bool Flagged, Set[] Sets);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A PR at 1 rep", "Back squat", 1, [Record("Back squat", 1, 105)],
            new Change(true, [new(5, 52.5m, true), new(1, 107.5m, false), new(1, 110, false), new(1, 100, false)]),
            new Change(true, [new(1, 110, true), new(3, 107.5m, false), new(1, 105, false)]),
            new Change(true, [new(1, 110, false), new(1, 110, false), new(1, 107.5m, false)]),
            new Change(true, [new(1, 105.01m, false)]),
            new Change(true, [new(3, 110, false), new(1, 110, true), new(1, 110, false)]),
            new Change(false, [new(5, 52.5m, false), new(1, 99.99m, false), new(1, 100, false), new(1, 107.5m, false), new(1, 60, false)]),
            new Change(false, [new(1, 97.5m, true), new(1, 100, true)]));
        yield return Of("A PR at 3 reps", "Deadlift", 3, [Record("Deadlift", 3, 120), Record("Deadlift", 1, 150)],
            new Change(true, [new(5, 60, true), new(3, 125, false), new(1, 140, false)]));
        yield return Of("A PR at 5 reps", "Bench press", 5, [Record("Bench press", 5, 62.5m)],
            new Change(false, [new(5, 30, false), new(5, 65, false), new(5, 67.5m, false)]));
        yield return Of("A PR of a lift that is dropped", "Snatch", 1, [Record("Snatch", 1, 80)],
            new Change(true, [new(3, 40, true), new(1, 82.5m, false), new(1, 85, false)]));
        yield return Of("The heaviest PR, then the earliest; one of the next day does not count", "Back squat", 1,
            [Record("Back squat", 1, 100, 5), Record("Back squat", 1, 110, 60), Record("Back squat", 1, 110, 30), Record("Back squat", 1, 120, -1), Record("Front squat", 1, 130)]);
        yield return Of("A PR of the day", "Back squat", 1, [Record("Back squat", 1, 100, 30), Record("Back squat", 1, 105)]);
        yield return Of("A PR under the bar", "Strict press", 1, [Record("Strict press", 1, 15)]);

        yield return Of("An estimate from another lift", "Clean", 1, [Record("Back squat", 1, 105)],
            new Change(true, [new(3, 35, true), new(1, 67.5m, false), new(1, 72.5m, false), new(1, 75, false)]),
            new Change(true, [new(3, 35, true), new(1, 67.5m, false)]),
            new Change(true, [new(3, 35, true), new(1, 70, false), new(3, 60, false), new(1, 40, true), new(1, 70, false)]),
            new Change(false, [new(3, 60, false), new(1, 62.49m, false), new(1, 62.5m, false), new(1, 80, false), new(1, 50, false), new(1, 90, false)]));
        yield return Of("An estimate from its own record at other reps", "Back squat", 5, [Record("Back squat", 1, 105)],
            new Change(true, [new(3, 45, true), new(5, 90, false), new(5, 92.5m, false)]));
        yield return Of("An estimate at 3 reps of a lift that is dropped", "Clean", 3, [Record("Clean", 1, 100)]);
        yield return Of("An estimate at the bar", "Strict press", 3, [Record("Bench press", 1, 30)]);

        yield return Of("The first PR of a press", "Sots press", 3, [],
            new Change(true, [new(10, 20, true), new(3, 30, false)]),
            new Change(false, [new(10, 20, false), new(3, 25, false), new(3, 27.5m, false)]));
        yield return Of("The first PR of a squat, whatever the reps asked for", "Back squat", 5, [],
            new Change(true, [new(3, 40, false)]),
            new Change(true, [new(10, 20, true), new(5, 25, true), new(3, 40, false)]));
        yield return Of("The first PR of a deadlift", "Hip thrust", 1, []);
        yield return Of("The first PR of a lift that is dropped", "Hang power snatch", 1, [Record("Snatch", 1, 80)], new Change(true, [new(3, 20, true), new(1, 35, false)]));

        // Every rounding to 2.5 kg, with the halves: all the loads of each attempt.
        foreach (var (lift, source, reps) in new[] { ("Back squat", "Back squat", 1), ("Back squat", "Back squat", 3), ("Snatch", "Snatch", 1), ("Clean", "Back squat", 1), ("Deadlift", "Deadlift", 5) })
        {
            var (movement, from) = (MadeUp.Lift(lift), MadeUp.Lift(source));
            decimal[] loads = [.. Enumerable.Range(0, 73).Select(i => 20 + i * 2.5m), 41.25m, 61.3m, 101.25m, 133.33m, 499.99m];
            yield return new($"{lift} x {reps} from a {source}, at each load", new { liftId = movement.Id, fromId = from.Id, reps, loads, on = Today },
                () => loads.Select(load => Attempt(movement, reps, [Record(source, reps, load)]).Sets.Select(s => s.LoadKg)));
        }

        decimal[] prs = [1m, 17.5m, 20m, 48.78m, 50m, 97.5m, 100m, 105m, 150m, 250m, 350m, 450m, 500m];
        yield return new("The load to beat a PR with", new { prs }, () => prs.Select(Domain.PrAttempts.TargetOf));
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo = 0) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    private static PrAttempt Attempt(Movement lift, int reps, RepMaxRecord[] records) =>
        Domain.PrAttempts.For(lift, MadeUp.Movements.Find(lift.NameKey)!, reps, Lifts, records, MadeUp.Movements, Today);

    /// <summary>The attempt, then the attempt with its own sets, flagged or not, then with each change.</summary>
    private static Case Of(string name, string lift, int reps, RepMaxRecord[] records, params Change[] changes)
    {
        var movement = MadeUp.Lift(lift);
        return new(name, new { liftId = movement.Id, reps, records, changes }, () =>
        {
            var proposed = Attempt(movement, reps, records);
            Set[] same = [.. proposed.PlanSets.Select(s => new Set(s.Reps, s.LoadKg, s.Kind == PrSetKind.Warmup))];
            return new
            {
                proposed = Told(proposed),
                changed = changes.Prepend(new(false, same)).Prepend(new(true, same)).Select(c =>
                {
                    var with = Domain.PrAttempts.With(proposed, MadeUp.Movements.Find(movement.NameKey)!, [.. c.Sets.Select(s => (s.Reps, s.LoadKg, s.Warmup))], c.Flagged);
                    return new { with.Sets, with.ReferenceKg, with.TargetKg, gain = with.Gain };
                }),
            };
        });
    }

    private static object Told(PrAttempt attempt) => new { attempt, planSets = attempt.PlanSets, gain = attempt.Gain };
}
