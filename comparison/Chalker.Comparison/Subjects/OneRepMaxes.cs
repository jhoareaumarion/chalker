using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The 1RM of a lift, recorded or estimated (ADR 0020): <see cref="Domain.OneRepMaxes"/>.</summary>
internal sealed class OneRepMaxes : Subject
{
    private static readonly Movement Clean = MadeUp.Lift("Clean");
    private static readonly Movement PowerClean = MadeUp.Lift("Power clean");
    private static readonly Movement MuscleClean = MadeUp.Lift("Muscle clean");
    private static readonly Movement Press = MadeUp.Lift("Strict press");
    private static readonly DateOnly Today = new(2026, 12, 12);

    private static readonly Dictionary<Guid, decimal> Family = new() { [Clean.Id] = 1m, [PowerClean.Id] = 0.85m, [MuscleClean.Id] = 0.6m };

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No record at all", Clean, Family);
        yield return Of("No record of the lift, nor of its family", Clean, Family, Record(Press, 1, 60));
        yield return Of("A lift without a ratio is never converted", Press, [], Record(Clean, 1, 100));

        foreach (var load in new[] { 0.01m, 7.5m, 50m, 52.5m, 53m, 57.5m, 100m, 499.99m, 500m })
        {
            foreach (var reps in RepMaxRecord.RepChoices)
            {
                yield return Of($"One record, {load.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg x {reps}", Clean, Family, Record(Clean, reps, load));
            }
        }

        yield return Of("A recorded 1RM wins over a heavier 3RM and 5RM", Clean, Family, Record(Clean, 5, 100), Record(Clean, 3, 100), Record(Clean, 1, 95));
        yield return Of("A 3RM wins over a 5RM", Clean, Family, Record(Clean, 5, 100), Record(Clean, 3, 90));
        yield return Of("The heaviest record of a rep count, whatever its date", Clean, Family, Record(Clean, 1, 100, 300), Record(Clean, 1, 95, 2), Record(Clean, 1, 97.5m, 30));
        yield return Of("The earliest of equal records", Clean, Family, Record(Clean, 1, 100, 2), Record(Clean, 1, 100, 90), Record(Clean, 1, 100, 30));
        yield return Of("The first entered of equal records of the same day", Clean, Family,
            MadeUp.Record(Clean, 1, 100, Today, MadeUp.Created.AddMinutes(1)), MadeUp.Record(Clean, 1, 100, Today, MadeUp.Created));
        yield return Of("A record of the day counts, one of the next day does not", Clean, Family, Record(Clean, 1, 90), Record(Clean, 1, 100, -1));

        yield return Of("Converted from the family", MuscleClean, Family, Record(PowerClean, 3, 60));
        yield return Of("Converted from the most recent source", Clean, Family, Record(PowerClean, 1, 90, 20), Record(MuscleClean, 1, 50, 10));
        yield return Of("Converted from the higher ratio on the same day", Clean, Family, Record(MuscleClean, 1, 50), Record(PowerClean, 1, 80));
        yield return Of("Converted from the heavier of two lifts of the same day and ratio", Clean, new() { [Clean.Id] = 1m, [PowerClean.Id] = 0.6m, [MuscleClean.Id] = 0.6m },
            Record(PowerClean, 1, 50), Record(MuscleClean, 1, 55));
        yield return Of("Its own 5RM wins over a conversion", Clean, Family, Record(Clean, 5, 60, 200), Record(PowerClean, 1, 90));
    }

    private static RepMaxRecord Record(Movement lift, int reps, decimal loadKg, int daysAgo = 0) => MadeUp.Record(lift, reps, loadKg, Today.AddDays(-daysAgo));

    private static Case Of(string name, Movement lift, Dictionary<Guid, decimal> ratios, params RepMaxRecord[] records) =>
        new(name, new { liftId = lift.Id, records, ratios, asOf = Today }, () => Domain.OneRepMaxes.Of(lift.Id, records, ratios, Today));
}
