using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The done sessions of this week and the weeks that met the target (ADR 0048): <see cref="Regularity"/>.</summary>
internal sealed class Regularities : Subject
{
    // A Wednesday; its week runs from Monday 14 to Sunday 20 December.
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static DateOnly Monday(int weeksAgo) => new DateOnly(2026, 12, 14).AddDays(-7 * weeksAgo);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No session at all", [], 3);
        yield return Of("The first week, no complete week yet", [Monday(0).AddDays(1)], 3);
        yield return Of("Sunday belongs to the week before", [Monday(1).AddDays(6), Monday(0), Today], null);
        yield return Of("Twelve weeks, eight are counted", [.. Enumerable.Range(0, 12).Select(Monday)], null);
        yield return Of("A missed week, the latest day given first", [.. Enumerable.Range(1, 8).Where(w => w != 5).Select(Monday)], null);
        yield return Of("The first session in the middle of a week", [Monday(3).AddDays(2), Monday(1)], null);
        yield return Of("Met at the target and not below", [Monday(2), Monday(2).AddDays(1), Monday(2).AddDays(2), Monday(1), Monday(1).AddDays(1), Monday(0)], 3);
        yield return Of("Two sessions the same day count twice", [Monday(1), Monday(1), Today, Today], 2);
        yield return Of("The target reached this week", [Monday(0), Monday(0).AddDays(1), Today], 3);
        yield return Of("A session after today does not count", [Monday(0), Today, Today.AddDays(1), Monday(0).AddDays(6)], 3);
        yield return Of("The first session given apart, before the days read", [Monday(1)], null, Monday(12));
        yield return Of("The first session given apart, a Sunday", [Monday(1)], 1, Monday(3).AddDays(-1));
        yield return Of("The first session given apart, without a day read", [], null, Monday(2));
        yield return Of("Today a Monday", [Monday(0), Monday(1)], null, null, Monday(0));
        yield return Of("Today a Sunday", [Monday(0), Monday(0).AddDays(6), Monday(1)], null, null, Monday(0).AddDays(6));
        yield return Of("Over the new year", [new(2026, 12, 28), new(2027, 1, 1), new(2027, 1, 3), new(2027, 1, 4)], 3, null, new(2027, 1, 5));
    }

    private static Case Of(string name, DateOnly[] doneDates, int? target, DateOnly? firstDone = null, DateOnly? on = null)
    {
        var today = on ?? Today;
        return new(name, new { doneDates, today, target, firstDone }, () =>
        {
            var regularity = Regularity.Of(doneDates, today, target, firstDone);
            return new { regularity, met = regularity.Met, reached = regularity.TargetReached };
        });
    }
}
