namespace Chalker.Comparison.Subjects;

/// <summary>The plates of a load, the fewest to take out for several, and those of them that are used.</summary>
internal sealed class BarbellPlates : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("Sizes", new { }, () => Domain.BarbellPlates.Sizes);

        // Every load of the page of a run, from under the bar to the most, then loads between two plates.
        decimal[] all = [.. Enumerable.Range(0, 401).Select(i => i * 1.25m), 19.99m, 20.01m, 71m, 72.49m, 500m];
        foreach (var bar in new[] { 20m, 15m, 15.5m })
        {
            yield return Of($"Every load on a bar of {bar:0.#} kg", all, bar, []);
        }

        // Two pairs of plates make 25 kg a side, and two of 5 kg are as few as one of 10: which one is kept, and in what order.
        decimal[][] pools = [[20m, 15m, 10m, 5m], [5m, 10m, 15m, 20m], [5m, 5m, 5m, 5m, 10m], [2.5m, 1.25m, 2.5m, 5m], [15m, 10m], [10m, 10m, 10m, 15m, 15m]];
        foreach (var (pool, i) in pools.Select((pool, i) => (pool, i)))
        {
            yield return Of($"Every load with plates taken out, {i + 1}", [.. all.Where(load => load <= 170m)], 20m, pool);
        }

        (string Name, decimal Bar, decimal[] Loads)[] sessions =
        [
            ("No load", 20m, []),
            ("The bar alone, and a load under it", 20m, [20m, 10m]),
            ("Only loads that cannot be made", 20m, [71m, 12.5m]),
            ("One load", 20m, [72.5m]),
            ("One plate", 20m, [60m]),
            ("Two plates make three loads", 20m, [40m, 50m, 70m, 50m, 71m, 12.5m, 20m]),
            ("Two plates of one size", 20m, [60m, 100m]),
            ("A warm-up, then the sets", 20m, [40m, 60m, 80m, 90m, 100m, 102.5m]),
            ("A bar of 15 kg", 15m, [35m, 42.5m, 47.5m, 50m]),
            ("Every small plate", 15m, [17.5m, 20m, 22.5m, 25m, 27.5m, 30m]),
            ("Far apart", 20m, [22.5m, 300m, 187.5m]),
            ("Heavy and many", 20m, [.. Enumerable.Range(0, 30).Select(i => 500m - (i * 12.5m))]),
            ("The most", 15m, [500m, 497.5m, 495m]),
        ];
        foreach (var (name, bar, loads) in sessions)
        {
            yield return Of(name, loads, bar, null);
        }

        yield return Of("Some of the plates taken out", [40m, 50m, 50m], 20m, pools[4]);
        yield return Of("A load corrected to one that the plates taken out do not make", [60m, 71m, 100m], 20m, pools[4]);
    }

    /// <summary>With the plates taken out given, or the fewest that make the loads.</summary>
    private static Case Of(string name, decimal[] loads, decimal bar, decimal[]? given) => new(name, new { loads, bar, given }, () =>
    {
        var takenOut = given ?? Domain.BarbellPlates.Fewest(loads, bar);
        return new
        {
            takenOut,
            sides = loads.Select(load => new { makes = Domain.BarbellPlates.Makes(load, bar), side = Domain.BarbellPlates.Side(load, bar, takenOut) }),
            used = Domain.BarbellPlates.Used(loads, bar, takenOut),
        };
    });
}
