namespace Chalker.Web.Pages.Sessions;

/// <summary>What the calendar needs of a session (#211): its day, whether it is done, and its kinds of part.</summary>
public sealed record CalendarSession(Guid Id, DateOnly PerformedOn, bool Planned, bool Wod, bool Strength, bool Renfo)
{
    /// <summary>The resource key of the type a day names: WOD, FORCE or RENFO, the first of these the session holds.</summary>
    public string? TypeKey => Wod ? "Cal.Type.Wod" : Strength ? "Cal.Type.Strength" : Renfo ? "Cal.Type.Renfo" : null;
}

/// <summary>A day and its sessions, in the order of the list.</summary>
public sealed record CalendarDay(DateOnly Date, IReadOnlyList<CalendarSession> Sessions)
{
    public const int MaxDots = 4;

    /// <summary>One dot per session, <see cref="MaxDots"/> at most; true for a plan, drawn hollow.</summary>
    public IEnumerable<bool> Dots => Sessions.Take(MaxDots).Select(s => s.Planned);

    /// <summary>The type the week strip names: only a day with a single session has one.</summary>
    public string? TypeKey => Sessions is [var only] ? only.TypeKey : null;
}

/// <summary>A week, Monday first.</summary>
public sealed record CalendarWeek(DateOnly Monday, IReadOnlyList<CalendarDay> Days)
{
    public DateOnly Sunday => Monday.AddDays(6);

    public int Done => Days.Sum(d => d.Sessions.Count(s => !s.Planned));

    /// <summary>Whether a day of the week is in the month that starts on <paramref name="month"/>.</summary>
    public bool Touches(DateOnly month) => SessionCalendar.MonthOf(Monday) == month || SessionCalendar.MonthOf(Sunday) == month;
}

public sealed record CalendarMonth(DateOnly First, int Done);

/// <summary>
/// The calendar over the sessions list (#211, ADR 0030): a week strip that unfolds into a month. The page holds every
/// week the athlete can move to, so that the script follows the scroll without a request; the server shows one week or
/// one month of them, which is all a browser without script gets.
/// </summary>
public sealed class SessionCalendar
{
    /// <summary>Longer stretches without a session are left out, so that one far date does not fill the page.</summary>
    private const int MaxEmptyMonths = 12;

    private SessionCalendar(IReadOnlyList<CalendarWeek> weeks, IReadOnlyList<CalendarMonth> months, DateOnly shown, bool monthView)
    {
        (Weeks, Months, MonthView) = (weeks, months, monthView);
        ShownWeek = weeks.FirstOrDefault(w => w.Sunday >= shown) ?? weeks[^1];
        ShownMonth = months.FirstOrDefault(m => m.First >= MonthOf(shown)) ?? months[^1];
    }

    public IReadOnlyList<CalendarWeek> Weeks { get; }

    public IReadOnlyList<CalendarMonth> Months { get; }

    public CalendarWeek ShownWeek { get; }

    public CalendarMonth ShownMonth { get; }

    public bool MonthView { get; }

    public bool Shows(CalendarWeek week) => MonthView ? week.Touches(ShownMonth.First) : week == ShownWeek;

    public static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <param name="sessions">The athlete's sessions, in the order of the list.</param>
    /// <param name="shown">The date whose week or month is shown.</param>
    public static SessionCalendar Build(IReadOnlyList<CalendarSession> sessions, DateOnly today, DateOnly shown, bool monthView)
    {
        var days = sessions.GroupBy(s => s.PerformedOn).ToDictionary(g => g.Key, g => (IReadOnlyList<CalendarSession>)[.. g]);
        // A year at the edge of what a date can hold has no week to show.
        var used = new SortedSet<DateOnly>(days.Keys.Where(d => d.Year is > 1 and < 9999).Select(MonthOf)) { MonthOf(today) };

        var months = new List<DateOnly>();
        foreach (var month in used)
        {
            if (months is [.., var last] && month <= last.AddMonths(MaxEmptyMonths + 1))
            {
                for (var empty = last.AddMonths(1); empty < month; empty = empty.AddMonths(1))
                {
                    months.Add(empty);
                }
            }

            months.Add(month);
        }

        var mondays = new SortedSet<DateOnly>();
        foreach (var month in months)
        {
            for (var monday = MondayOf(month); monday < month.AddMonths(1); monday = monday.AddDays(7))
            {
                mondays.Add(monday);
            }
        }

        var weeks = mondays
            .Select(monday => new CalendarWeek(monday, [.. Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).Select(date => new CalendarDay(date, days.GetValueOrDefault(date) ?? []))]))
            .ToList();
        var counted = months
            .Select(month => new CalendarMonth(month, sessions.Count(s => !s.Planned && MonthOf(s.PerformedOn) == month)))
            .ToList();
        return new SessionCalendar(weeks, counted, shown, monthView);
    }
}
