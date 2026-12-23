using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Edwards' TRIMP from the seconds in the zones: <see cref="CardioDose"/>.</summary>
internal sealed class CardioDoses : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No zones", null);
        yield return Of("Four zones", [60, 60, 60, 60]);
        yield return Of("Six zones", [60, 60, 60, 60, 60, 60]);
        yield return Of("A negative time", [60, 60, -1, 60, 60]);
        yield return Of("No time at all", [0, 0, 0, 0, 0]);
        yield return Of("Halves of a minute go up", [29, 30, 89, 90, 150]);
        yield return Of("A workout", [480, 600, 900, 650, 492]);
    }

    private static Case Of(string name, int[]? zoneSeconds) =>
        new(name, new { zoneSeconds }, () => new { minutes = CardioDose.ZoneMinutes(zoneSeconds), dose = CardioDose.Of(zoneSeconds) });
}
