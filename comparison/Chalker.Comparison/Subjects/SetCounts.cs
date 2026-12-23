using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What a set counts in a score, and in which unit: <see cref="PartMovement.Count"/>.</summary>
internal sealed class SetCounts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Neither reps nor a quantity", null);
        yield return Of("Reps alone", 12);
        foreach (var unit in Enum.GetValues<QuantityUnit>())
        {
            yield return Of($"Reps and a quantity: {unit}", 12, (unit, 30m));
            yield return Of($"Not a whole number: {unit}", null, (unit, 12.99m));
            yield return Of($"Nothing of it: {unit}", 7, (unit, 0m));
        }

        yield return Of("Half a minute", null, (QuantityUnit.Minute, 0.5m));
        yield return Of("Minutes that are not whole seconds", null, (QuantityUnit.Minute, 1.33m));
        yield return Of("Calories before metres, whatever the order", null, (QuantityUnit.M, 500m), (QuantityUnit.Cal, 20m));
        yield return Of("Metres before seconds", 3, (QuantityUnit.Second, 90m), (QuantityUnit.M, 400m));
        yield return Of("Seconds before minutes", null, (QuantityUnit.Minute, 2m), (QuantityUnit.Second, 45m));
        yield return Of("No calorie, so the metres", 3, (QuantityUnit.Cal, 0m), (QuantityUnit.M, 400m));
        yield return Of("The first of two of a unit", 3, (QuantityUnit.Cal, 10m), (QuantityUnit.Cal, 20m));
    }

    private static Case Of(string name, int? reps, params (QuantityUnit, decimal)[] quantities) =>
        new(name, new { reps, quantities }, () => new { count = PartMovement.Count(reps, quantities), unit = PartMovement.CountedUnit(quantities) });
}
