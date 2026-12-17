namespace Chalker.Domain;

/// <summary>
/// The Régularité block of the home page (#613, ADR 0048): the done sessions of this week, and how many of the last
/// complete weeks (Monday to Sunday) met the weekly target, or held a session when there is none. Not a streak: a missed
/// week lowers the count by one and never resets it. Stores nothing.
/// </summary>
/// <param name="ThisWeek">The done sessions from this week's Monday to today.</param>
/// <param name="Target">The weekly target of the athlete, null for none.</param>
/// <param name="Weeks">The complete weeks of the window, oldest first: whether each was met. Empty before a complete week.</param>
public sealed record Regularity(int ThisWeek, int? Target, IReadOnlyList<bool> Weeks)
{
    /// <summary>The weeks of the window.</summary>
    public const int WindowWeeks = 8;

    public const int MinTarget = 1;

    public const int MaxTarget = 7;

    /// <summary>The weeks that met the target.</summary>
    public int Met => Weeks.Count(w => w);

    public bool TargetReached => Target is { } target && ThisWeek >= target;

    /// <summary>The Monday of the week of a date.</summary>
    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>
    /// The block, from the dates of the athlete's done sessions (those from the window's first Monday on are enough),
    /// today in their zone, their target, and the date of their first done session (null: none, so no block).
    /// </summary>
    public static Regularity Of(IReadOnlyCollection<DateOnly> doneDates, DateOnly today, int? target, DateOnly? firstDone = null)
    {
        var monday = MondayOf(today);
        var first = firstDone ?? (doneDates.Count > 0 ? doneDates.Min() : (DateOnly?)null);
        var weeks = new List<bool>();
        if (first is { } start)
        {
            var from = MondayOf(start);
            for (var week = monday.AddDays(-7 * WindowWeeks); week < monday; week = week.AddDays(7))
            {
                if (week >= from)
                {
                    var count = doneDates.Count(d => d >= week && d < week.AddDays(7));
                    weeks.Add(count >= (target ?? 1));
                }
            }
        }

        return new(doneDates.Count(d => d >= monday && d <= today), target, weeks);
    }
}
