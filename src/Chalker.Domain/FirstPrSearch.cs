namespace Chalker.Domain;

/// <summary>
/// The rules of the first-PR search of a strength lift (#571, ADR 0045, <c>lift-links.md</c>): sets of 3 from the empty
/// bar, each next load chosen from the reps the athlete says they had left. The run writes these figures on the page;
/// the script holds none of them.
/// </summary>
public static class FirstPrSearch
{
    /// <summary>The reps of a set of the search.</summary>
    public const int Reps = 3;

    /// <summary>The most reps in reserve that can be said: 5 means 5 or more.</summary>
    public const int MaxReserve = 5;

    /// <summary>The search stops once this many reps or fewer were left: the set was the max.</summary>
    public const int StopAt = 1;

    /// <summary>Squats, deadlifts and the hip thrust step up faster than the presses (<c>lift-links.md</c>).</summary>
    public static bool LowerBody(SeedMovement seed) => seed.Pattern is "squat" or "hinge" || seed.Family is "squat" or "deadlift";

    /// <summary>Whether the search is over after a set with this many reps left.</summary>
    public static bool Stops(int reserve) => reserve <= StopAt;

    /// <summary>
    /// The load to add after a set, in kg: 10, 5 and 2,5 for 5 or more, 3 to 4 and 2 reps left on a lower-body lift; 5,
    /// 2,5 and 2,5 on an upper-body lift. 0 when the search stops.
    /// </summary>
    public static decimal Add(bool lowerBody, int reserve) => Stops(reserve) ? 0m
        : reserve >= 5 ? (lowerBody ? 10m : 5m)
        : reserve >= 3 ? (lowerBody ? 5m : 2.5m)
        : 2.5m;

    /// <summary>The rest before the next set, in seconds: 2 minutes, 3 once 3 or fewer were left.</summary>
    public static int RestSeconds(int reserve) => reserve <= 3 ? 180 : 120;

    /// <summary>The next load, or null when the search stops or the bar could not hold it.</summary>
    public static decimal? Next(decimal loadKg, bool lowerBody, int reserve) =>
        Add(lowerBody, reserve) is > 0 and var add && loadKg + add <= Kilograms.Max ? loadKg + add : null;
}
