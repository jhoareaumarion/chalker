using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The estimate of a lift at 1, 3 and 5 reps, from the athlete's records (ADR 0045): <see cref="Domain.LiftEstimates"/>.
/// The lifts are those of the seed, and <c>others</c>.
/// </summary>
internal sealed class LiftEstimates : Subject
{
    private static readonly Movement[] Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift)];
    private static readonly DateOnly Today = new(2026, 12, 12);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No record", ["Back squat", "Clean"]);

        // Every link there is, and every one there is not.
        foreach (var source in Lifts)
        {
            yield return Of($"Every lift from a {source.Name}", Lifts, [], Record(source.Name, 1, 101.3m));
        }

        // Rounded down after a division: 70 kg x 5 to a 1RM and back is 70.000...02, 72.5 kg may be 72.499...
        foreach (var (lift, source, reps) in new[] { ("Back squat", "Back squat", 1), ("Back squat", "Back squat", 3), ("Back squat", "Back squat", 5), ("Back squat", "Deadlift", 1), ("Strict press", "Push press", 1), ("Hang clean", "Power clean", 3), ("Power clean", "Hang clean", 5) })
        {
            var (movement, from) = (MadeUp.Lift(lift), MadeUp.Lift(source));
            decimal[] loads = [.. Enumerable.Range(0, 65).Select(i => 20 + i * 2.5m)];
            yield return new($"{lift} from a {source} x {reps}, at each load", new { liftId = movement.Id, fromId = from.Id, reps, loads, on = Today },
                () => loads.Select(load => Estimates([movement], Lifts, [Record(source, reps, load)])));
        }

        // Exactly on a step of 2.5 kg, a hundredth under it, and near the bar.
        foreach (var load in new[] { 0.01m, 19.99m, 20m, 22.49m, 22.5m, 102.49m, 102.5m, 500m })
        {
            yield return Of($"Its own 1RM of {load.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg", ["Back squat"], Record("Back squat", 1, load));
        }

        yield return Of("A link that ends exactly on a step", ["Clean", "Strict press"], Record("Back squat", 1, 125), Record("Bench press", 1, 100));

        yield return Of("Its own record wins over another lift, however old and light", ["Clean"], Record("Clean", 5, 30, 900), Record("Squat clean", 1, 100));
        yield return Of("Its own 1RM wins over its 3RM, and its 3RM over its 5RM", ["Clean", "Snatch"], Record("Clean", 5, 100), Record("Clean", 3, 100), Record("Clean", 1, 90), Record("Snatch", 5, 80), Record("Snatch", 3, 70));
        yield return Of("A record of the day counts, one of the next day does not", ["Back squat", "Deadlift", "Clean"], Record("Back squat", 1, 100), Record("Back squat", 1, 140, -1), Record("Clean", 1, 100, -1));
        yield return Of("Only records of the next day", ["Back squat", "Deadlift"], Record("Back squat", 1, 100, -1));

        yield return Of("The smallest error class wins over a more recent record", ["Clean", "Thruster", "Hang clean"],
            Record("Power clean", 1, 80, 300), Record("Hang clean", 1, 80, 200), Record("Back squat", 1, 150, 100), Record("Front squat", 1, 120, 50), Record("Hang power clean", 1, 90));
        yield return Of("A link across families wins over one of the family without evidence", ["Clean"], Record("Muscle clean", 1, 60), Record("Hang power clean", 1, 70), Record("Back squat", 1, 120, 100));
        yield return Of("The worse class of the two lifts of a link", ["Hang clean"], Record("Muscle clean", 1, 60), Record("Hang power clean", 1, 70, 10), Record("Clean", 1, 80, 20));
        yield return Of("A variant of the lift wins over a more recent one of the family", ["Clean"], Record("Squat clean", 1, 80, 30), Record("Hang clean", 1, 80));
        yield return Of("Taken back to the reps it was converted from, through a link", ["Back squat"], Record("Deadlift", 5, 57.5m));
        yield return Of("A ratio that is rounded down: 70 kg is just missed", ["Clean"], Record("Power clean", 1, 59.5m));
        yield return Of("A ratio that is rounded down, and a load that ends on 100 kg", ["Clean"], Record("Hang clean", 1, 90));
        yield return Of("The most recent record of a class", ["Strict press", "Clean"], Record("Push press", 1, 65, 60), Record("Bench press", 1, 100, 30), Record("Front squat", 1, 100, 30), Record("Back squat", 1, 100, 31));
        yield return Of("The lower estimate of the same day", ["Strict press", "Clean", "Snatch"], Record("Push press", 1, 65), Record("Bench press", 1, 100), Record("Front squat", 1, 100), Record("Back squat", 1, 100), Record("Clean and jerk", 1, 90), Record("Clean", 1, 100));
        yield return Of("The same class, day and estimate: the first of the lifts", ["Power clean"], Record("Squat clean", 1, 100), Record("Clean", 1, 100));
        yield return Of("The estimates of two lifts compared before they are rounded", ["Snatch"], Record("Clean and jerk", 1, 100), Record("Clean", 1, 103));
        yield return Of("Never two links in a row", ["Power clean", "Snatch", "Overhead squat"], Record("Back squat", 1, 105));

        var added = Movement.AddedBy(MadeUp.Id("An athlete"), "Zercher squat", true, MadeUp.Created);
        var unknown = MadeUp.Lift("Anderson squat");
        var sameName = Movement.AddedBy(MadeUp.Id("An athlete"), "Back squat", true, MadeUp.Created);
        var completed = Movement.AddedBy(MadeUp.Id("An athlete"), "Back squat", true, MadeUp.Created);
        completed.Complete(MadeUp.Created.AddDays(30));
        yield return Of("A lift that an athlete added: from its own record only", [added], [added], MadeUp.Record(added, 5, 80, Today), Record("Back squat", 1, 105));
        yield return Of("A lift that an athlete added, without a record", [added], [added], Record("Back squat", 1, 105));
        yield return Of("A lift that the seed no longer holds", [unknown, MadeUp.Lift("Deadlift")], [unknown], Record("Back squat", 1, 105));
        yield return Of("A record of a lift that the seed no longer holds", [unknown, MadeUp.Lift("Deadlift")], [unknown], MadeUp.Record(unknown, 3, 100, Today));
        yield return Of("A lift added with the name of one of the seed links to nothing", [sameName, MadeUp.Lift("Deadlift")], [sameName], MadeUp.Record(sameName, 1, 100, Today));
        yield return Of("A lift added with the name of one of the seed, without a record", [sameName], [sameName], Record("Deadlift", 1, 100));
        yield return Of("A lift added, that the seed took in since", [completed, MadeUp.Lift("Deadlift")], [completed], MadeUp.Record(completed, 1, 100, Today));

        decimal[] rounded = [0m, 18.74m, 20m, 21.24m, 21.25m, 21.26m, 22.5m, 23.75m, 26.25m, 28.7499m, 28.75m, 101.24m, 101.25m, 103.75m, 512.5m];
        yield return new("To the nearest 2.5 kg", new { loads = rounded }, () => rounded.Select(Domain.LiftEstimates.Round));
    }

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo = 0) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    private static Case Of(string name, string[] lifts, params RepMaxRecord[] records) => Of(name, [.. lifts.Select(MadeUp.Lift)], [], records);

    private static Case Of(string name, Movement[] lifts, Movement[] others, params RepMaxRecord[] records) =>
        new(name, new { liftIds = lifts.Select(l => l.Id), others, records }, () => Estimates(lifts, [.. Lifts, .. others], records));

    private static object Estimates(Movement[] lifts, Movement[] sources, RepMaxRecord[] records) =>
        lifts.Select(lift => RepMaxRecord.RepChoices.Select(reps => Domain.LiftEstimates.Of(lift, reps, sources, records, MadeUp.Movements, Today) is { } e
            ? new { e.LoadKg, fromId = e.From.Id, e.FromReps, e.FromAnotherLift }
            : null));
}
