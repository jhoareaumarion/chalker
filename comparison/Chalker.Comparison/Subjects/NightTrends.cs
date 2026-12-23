using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What the trends read of the nights: the gaps of each day, the last 7 nights and the sleep by week
/// (<see cref="Domain.Trends"/>). The gaps of the RMSSD are given to 9 decimals, as in <see cref="NightReadings"/>.
/// </summary>
internal sealed class NightTrends : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No night", []);
        yield return Of("Twelve weeks of nights", MadeUpNights.Days(0, 84));
        yield return Of("The bands become active on the way, without a heart rate at first", MadeUpNights.Days(0, 30, i => MadeUpNights.Of(i, 50 + (i % 7), i > 20 ? null : 50 + (i % 3))));
        yield return Of("Another watch from 30 days ago", MadeUpNights.Days(0, 60, i => MadeUpNights.Usual(i, i > 30 ? "garmin" : "polar")));

        // The last 7 nights: gaps, nights without a value, and the usual duration.
        yield return Of("Nights missing in the last 7, given in any order", [.. MadeUpNights.Days(7, 28), MadeUpNights.Usual(0), MadeUpNights.Usual(4), MadeUpNights.Usual(1), MadeUpNights.Usual(5)]);
        yield return Of("Nights without a duration or an RMSSD", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, i is 1 or 3 ? null : 50, seconds: i is 2 or 3 or 12 ? 0 : 27000 + i)));
        yield return Of("Three nights have no mean", MadeUpNights.Days(0, 3));
        yield return Of("Four nights, a mean on a half", MadeUpNights.Days(0, 4, i => MadeUpNights.Of(i, 60, seconds: i < 2 ? 27000 : 27001)));
        yield return Of("No night in the last 7", MadeUpNights.Days(9, 5));
        yield return Of("13 nights before the last 7", MadeUpNights.Days(0, 20));
        yield return Of("14 nights before the last 7", MadeUpNights.Days(0, 21));
        yield return Of("The 28 nights before the last 7 and one more", MadeUpNights.Days(0, 36, i => MadeUpNights.Of(i, 60, seconds: i >= 35 ? 10 : 27000 + (100 * i))));
        yield return Of("The same watch twice a night, the first given counts", [.. MadeUpNights.Days(0, 21), .. MadeUpNights.Days(0, 21, i => MadeUpNights.Of(i, 90, seconds: 10000))]);

        // The sleep by week, before Monday 21 December.
        yield return Of("Bedtimes across midnight", MadeUpNights.Days(2, 5, i => MadeUpNights.Of(i, 60, seconds: 25000 + i, bedtime: (i - 4) * 60)));
        yield return Of("Two nights are too few, three are enough", [.. MadeUpNights.Days(2, 2), .. MadeUpNights.Days(9, 3), .. MadeUpNights.Days(16, 3, i => MadeUpNights.Of(i, 60, seconds: i == 17 ? 0 : 27000))]);
        yield return Of("The Sunday before, and the Monday of today's week", MadeUpNights.Days(0, 5));
        yield return Of("Means and spreads that fall on a half", [.. MadeUpNights.Days(2, 4, i => MadeUpNights.Of(i, 60, seconds: i < 4 ? 27000 : 27001, bedtime: i < 4 ? 0 : 1)), .. MadeUpNights.Days(9, 4, i => MadeUpNights.Of(i, 60, bedtime: i < 11 ? -720 : -719))]);
        yield return Of("In Auckland", MadeUpNights.Days(0, 40), "Pacific/Auckland");
        foreach (var (followed, other) in new[] { ("garmin", "polar"), ("polar", "garmin") })
        {
            // Both the same nights, but the last: the one that gave it is followed.
            yield return Of($"Two watches the same nights, the {followed} followed", [.. MadeUpNights.Days(3, 20, i => MadeUpNights.Of(i, 60, seconds: 20000, provider: other)), .. MadeUpNights.Days(2, 21, i => MadeUpNights.Usual(i, followed))]);
        }

        // On Sunday 27 December, the week before is read as on Sunday 20: 14 nights without data since then stop nothing.
        yield return Of("Two watches the same nights, none for the last 14", [.. MadeUpNights.Days(9, 4, i => MadeUpNights.Of(i, 60, seconds: 20000, provider: "garmin")), .. MadeUpNights.Days(9, 5)], on: new(2026, 12, 27));
        yield return Of("Two other watches on nights that the one followed missed", [.. MadeUpNights.Days(2, 2, i => MadeUpNights.Usual(i, "zepp")), .. MadeUpNights.Days(4, 5, i => MadeUpNights.Usual(i)), .. MadeUpNights.Days(4, 5, i => MadeUpNights.Of(i, 60, seconds: 20000, provider: "garmin"))]);
    }

    private static Case Of(string name, IEnumerable<Night> given, string zone = "Europe/Paris", DateOnly? on = null)
    {
        var (nights, today) = (given.ToList(), on ?? MadeUpNights.Today);
        return new(name, new { nights, today, zone }, () =>
        {
            var last = Domain.Trends.LastNights(nights, today);
            return new
            {
                gaps = Domain.Trends.Nights(nights, today).Select(g => g with { Rmssd = g.Rmssd is { } gap ? NightReadings.Round(gap) : null }),
                lastNights = last,
                meanSeconds = last?.MeanSeconds,
                sleep = Domain.Trends.Sleep(nights, today, TimeZoneInfo.FindSystemTimeZoneById(zone)),
            };
        });
    }
}
