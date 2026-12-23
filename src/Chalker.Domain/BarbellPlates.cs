using System.Numerics;

namespace Chalker.Domain;

/// <summary>
/// The plates of a barbell load (#333): the same on each side, as many of each size as needed. Lists are those of one
/// side, the largest plate first.
/// </summary>
public static class BarbellPlates
{
    /// <summary>The plates there are, in kg. No 25 kg plate: the athletes do not use it (#1021).</summary>
    public static readonly IReadOnlyList<decimal> Sizes = [20m, 15m, 10m, 5m, 2.5m, 1.25m];

    // A side is counted in smallest plates.
    private static readonly int[] Units = [.. Sizes.Select(s => (int)(s / Sizes[^1]))];

    /// <summary>Whether plates on the bar give exactly this load; the bar alone counts.</summary>
    public static bool Makes(decimal loadKg, decimal barKg) => loadKg >= barKg && (loadKg - barKg) % (2 * Sizes[^1]) == 0;

    /// <summary>
    /// The fewest plates a side from which every one of these loads can be made, taking plates off and putting them
    /// back. A load that cannot be made asks for none.
    /// </summary>
    public static IReadOnlyList<decimal> Fewest(IEnumerable<decimal> loadsKg, decimal barKg)
    {
        var targets = loadsKg.Where(l => Makes(l, barKg)).Select(l => SideUnits(l, barKg)).Where(u => u > 0).Distinct().ToArray();
        if (targets.Length == 0)
        {
            return [];
        }

        var chosen = new List<int>();
        var max = targets.Max();
        // Bit n of reach: the chosen plates can add up to n. One plate more until every target is reached.
        bool Search(int more, int from, int sum, BigInteger reach)
        {
            if (more == 0)
            {
                return targets.All(t => !(reach >> t).IsEven);
            }

            for (var i = from; i < Units.Length && sum + (more * Units[i]) >= max; i++)
            {
                chosen.Add(Units[i]);
                if (Search(more - 1, i, sum + Units[i], reach | (reach << Units[i])))
                {
                    return true;
                }

                chosen.RemoveAt(chosen.Count - 1);
            }

            return false;
        }

        var count = 1;
        while (!Search(count, 0, 0, BigInteger.One))
        {
            count++;
        }

        return [.. chosen.Select(u => u * Sizes[^1])];
    }

    /// <summary>
    /// The plates a side for a load, the fewest of those taken out, or of all when they do not make it. Null when no
    /// plates make the load.
    /// </summary>
    public static IReadOnlyList<decimal>? Side(decimal loadKg, decimal barKg, IReadOnlyList<decimal> takenOut)
    {
        if (!Makes(loadKg, barKg))
        {
            return null;
        }

        var units = SideUnits(loadKg, barKg);
        var best = new List<decimal>?[units + 1];
        best[0] = [];
        foreach (var plate in takenOut.OrderByDescending(p => p))
        {
            var size = (int)(plate / Sizes[^1]);
            for (var sum = units; sum >= size; sum--)
            {
                if (best[sum - size] is { } less && (best[sum] is null || best[sum]!.Count > less.Count + 1))
                {
                    best[sum] = [.. less, plate];
                }
            }
        }

        if (best[units] is { } found)
        {
            return found;
        }

        var side = new List<decimal>();
        for (var i = 0; i < Units.Length; i++)
        {
            for (; units >= Units[i]; units -= Units[i])
            {
                side.Add(Sizes[i]);
            }
        }

        return side;
    }

    /// <summary>The plates a side that these loads use among those taken out: of each size, the most one load takes.</summary>
    public static IReadOnlyList<decimal> Used(IEnumerable<decimal> loadsKg, decimal barKg, IReadOnlyList<decimal> takenOut) =>
        [.. loadsKg.SelectMany(l => (Side(l, barKg, takenOut) ?? []).GroupBy(p => p))
            .GroupBy(g => g.Key)
            .OrderByDescending(g => g.Key)
            .SelectMany(g => Enumerable.Repeat(g.Key, g.Max(side => side.Count())))];

    private static int SideUnits(decimal loadKg, decimal barKg) => (int)((loadKg - barKg) / (2 * Sizes[^1]));
}
