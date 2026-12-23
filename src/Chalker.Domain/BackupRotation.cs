namespace Chalker.Domain;

/// <summary>
/// Which backups of an athlete's phone are kept (#1092, ADR 0066): the last 7 daily ones and the last 4 weekly ones. A daily
/// one is the newest of a calendar day, a weekly one the newest of a week, Monday to Sunday, both in the athlete's time zone.
/// Only days and weeks that have a backup count, so a break in training makes nothing go. One backup is often both, this
/// week's always: ten are kept at most.
/// The order is that of arrival, which the identifiers (UUID version 7) give, and not that of the clock: the last received
/// is always kept, and one dated in the future takes one place among the others.
/// </summary>
public static class BackupRotation
{
    public const int Days = 7;

    public const int Weeks = 4;

    public static IReadOnlySet<Guid> Kept(IEnumerable<(Guid Id, DateTimeOffset ReceivedAt)> backups, TimeZoneInfo zone)
    {
        var daily = backups
            .OrderByDescending(b => b.Id)
            .Select(b => (b.Id, Day: DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(b.ReceivedAt, zone).DateTime)))
            .DistinctBy(b => b.Day)
            .ToList();
        var weekly = daily.DistinctBy(b => Regularity.MondayOf(b.Day));
        return daily.Take(Days).Concat(weekly.Take(Weeks)).Select(b => b.Id).ToHashSet();
    }
}
