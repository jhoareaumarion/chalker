using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Days counted, their weeks, which start on a Monday, and the days as the pages write them.</summary>
internal sealed class Days : Subject
{
    private static readonly string[] Formats =
    [
        "d MMMM yyyy", "d MMM yyyy", "MMMM yyyy", "MMM yyyy", "MMM", "dddd d MMMM yyyy", "dddd d MMMM", "dddd d MMM yyyy", "dddd d MMM", "dddd", "ddd d MMM yyyy", "ddd d MMM", "ddd d", "d MMM", "%d",
    ];

    protected override IEnumerable<Case> Cases()
    {
        // A week, then the first and the last day of each month of a leap year.
        var days = Enumerable.Range(0, 8).Select(i => new DateOnly(2026, 12, 21).AddDays(i))
            .Concat(Enumerable.Range(1, 12).SelectMany(m => new[] { new DateOnly(2028, m, 1), new DateOnly(2028, m, 1).AddMonths(1).AddDays(-1) }))
            .Append(new(1969, 12, 31)).Append(new(2000, 2, 29));
        foreach (var day in days)
        {
            yield return new(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), new { day, formats = Formats }, () => new
            {
                number = day.DayNumber,
                monday = Regularity.MondayOf(day),
                moved = new[] { -366, -84, -1, 0, 1, 7, 31, 365 }.Select(day.AddDays),
                french = Formats.Select(f => day.ToString(f, CultureInfo.CurrentCulture)),
            });
        }
    }
}
