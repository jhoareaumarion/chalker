using System.Globalization;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The weeks and the months of the calendar over the list, and which of them shows a day: <see cref="SessionCalendar"/>.</summary>
internal sealed class SessionCalendars : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 23);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No session", Today, []);
        yield return Of("Two sessions a day, five another, and a plan", Today, [On("2026-12-28", planned: true), On("2026-12-23"), On("2026-12-23", planned: true), .. Enumerable.Range(0, 5).Select(i => On("2026-12-21", planned: i == 0))]);
        yield return Of("Every type alone", Today,
        [
            On("2026-12-22", wod: true), On("2026-12-21", strength: true), On("2026-12-20", renfo: true), On("2026-12-19"),
            On("2026-12-18", wod: true, strength: true, renfo: true), On("2026-12-17", strength: true, renfo: true),
        ]);
        yield return Of("A month that starts on a Monday, and one that ends on a Sunday", new(2026, 6, 15), [On("2026-05-31"), On("2026-06-01")]);
        yield return Of("Twelve months without a session, which stay", Today, [On("2025-11-30")]);
        yield return Of("Thirteen months without a session, which are left out", Today, [On("2025-10-31")]);
        yield return Of("A far plan and a far session", Today, [On("2031-01-01", planned: true), On("2026-12-01"), On("2019-02-28")]);
        yield return Of("Years at the edge of what a date can hold", Today, [On("9999-12-31"), On("9998-12-31"), On("0002-01-01"), On("0001-12-31")]);
        yield return Of("A leap day", new(2028, 3, 1), [On("2028-02-29")]);
        foreach (var shown in new[] { "2026-12-27", "2026-12-28", "2027-01-31", "2027-06-01", "2026-10-31", "2026-11-01", "2020-01-01" })
        {
            yield return Of($"Asked for {shown}", Today, [On("2026-12-28"), On("2026-11-03")], shown);
        }

        yield return Of("Asked for a day in a stretch left out", Today, [On("2020-05-05")], "2022-01-01");
    }

    private static CalendarSession On(string day, bool planned = false, bool wod = false, bool strength = false, bool renfo = false) =>
        new(Guid.NewGuid(), DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture), planned, wod, strength, renfo);

    private static Case Of(string name, DateOnly today, CalendarSession[] sessions, string? asked = null)
    {
        var shown = asked is null ? today : DateOnly.ParseExact(asked, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        // Its type is worked out: the app does it for a day.
        var given = sessions.Select(s => new { s.Id, s.PerformedOn, s.Planned, s.Wod, s.Strength, s.Renfo });
        return new(name, new { sessions = given, today, shown }, () =>
        {
            var calendar = SessionCalendar.Build(sessions, today, shown, monthView: false);
            var monthly = SessionCalendar.Build(sessions, today, shown, monthView: true);
            return new
            {
                mondays = calendar.Weeks.Select(w => w.Monday),
                months = calendar.Months.Select(m => m.First),
                days = calendar.Weeks.SelectMany(w => w.Days).Where(d => d.Sessions.Count > 0).Select(d => new { d.Date, sessions = d.Sessions.Select(s => s.Id), type = d.TypeKey }),
                wholeWeeks = calendar.Weeks.All(w => w.Days.Select(d => d.Date).SequenceEqual(Enumerable.Range(0, 7).Select(w.Monday.AddDays))),
                week = calendar.ShownWeek.Monday,
                month = monthly.ShownMonth.First,
                weeksOfMonth = monthly.Weeks.Where(monthly.Shows).Select(w => w.Monday),
            };
        });
    }
}
