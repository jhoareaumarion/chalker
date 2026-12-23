using System.Globalization;
using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #1092: the last 7 daily and 4 weekly backups, in the athlete's time zone.
public class BackupRotationTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    [Fact]
    public void One_a_day_keeps_seven_days_and_the_last_of_the_weeks_before()
    {
        // 2026-12-23 is a Wednesday; the weeks before end on 20, 13 and 6 December.
        var daily = Enumerable.Range(0, 40).Select(i => Date("2026-12-23").AddDays(-i)).Select(d => $"{d:yyyy-MM-dd}T20:00Z");

        Assert.Equal(
            ["2026-12-23", "2026-12-22", "2026-12-21", "2026-12-20", "2026-12-19", "2026-12-18", "2026-12-17", "2026-12-13", "2026-12-06"],
            Kept(daily, Paris).Select(k => k[..10]));
    }

    // Applied after each backup, as the server does: a weekly one must not have been removed as a daily one before.
    [Fact]
    public void Day_after_day_never_more_than_ten_are_kept_and_the_weekly_ones_survive()
    {
        var kept = new List<string>();
        for (var day = Date("2026-10-01"); day <= Date("2026-12-31"); day = day.AddDays(1))
        {
            kept = Kept([.. kept, $"{day:yyyy-MM-dd}T06:00Z", $"{day:yyyy-MM-dd}T20:00Z"], Paris);
            Assert.InRange(kept.Count, 1, 10);
            Assert.Equal($"{day:yyyy-MM-dd}T20:00Z", kept[0]);
            if (day >= Date("2026-11-01"))
            {
                Assert.Equal(4, kept.Select(k => Regularity.MondayOf(Date(k[..10]))).Distinct().Count());
            }
        }
    }

    [Fact]
    public void Sunday_and_Monday_are_two_weeks_at_midnight_of_the_athlete_not_of_UTC()
    {
        // Sunday 20 December at 23:59 in Paris, then Monday at 00:00: 22:59 and 23:00 UTC of the same UTC day.
        string[] backups = ["2026-12-20T23:00Z", "2026-12-20T22:59Z"];

        Assert.Equal(backups, Kept(backups, Paris));
        Assert.Equal(["2026-12-20T23:00Z"], Kept(backups, TimeZoneInfo.Utc));
    }

    [Fact]
    public void A_week_across_the_new_year_is_one_week()
    {
        // Monday 28 December to Sunday 3 January. Seven later days push it out of the daily ones.
        string[] week = ["2027-01-03T10:00Z", "2027-01-01T10:00Z", "2026-12-31T10:00Z", "2026-12-28T10:00Z"];
        var later = Enumerable.Range(4, 7).Select(d => $"2027-01-{d:00}T10:00Z").Reverse();

        Assert.Equal([.. later, "2027-01-03T10:00Z"], Kept([.. later, .. week], Paris));
    }

    [Theory]
    // The night of 28 March 2027 has no 02:00 to 03:00, and its day has 23 hours: 27 March 23:00 UTC to 28 March 22:00 UTC.
    [InlineData("2027-03-27T22:59Z", "2027-03-27T23:00Z", "2027-03-28T21:59Z", "2027-03-28T22:00Z")]
    // The night of 31 October 2027 has 02:00 to 03:00 twice, and its day has 25 hours: 30 October 22:00 UTC to 31 October 23:00 UTC.
    [InlineData("2027-10-30T21:59Z", "2027-10-30T22:00Z", "2027-10-31T22:59Z", "2027-10-31T23:00Z")]
    public void The_day_the_clock_changes_is_one_day(string dayBefore, string first, string last, string dayAfter) =>
        Assert.Equal([dayAfter, last, dayBefore], Kept([dayBefore, first, last, dayAfter], Paris));

    // The same hour of the clock twice: the second one is the newest.
    [Fact]
    public void In_the_hour_that_repeats_the_newest_is_the_one_received_last() =>
        Assert.Equal(["2027-10-31T01:15Z"], Kept(["2027-10-31T01:15Z", "2027-10-31T00:45Z"], Paris));

    [Fact]
    public void Days_and_weeks_without_a_backup_do_not_count()
    {
        string[] backups = ["2026-12-23T10:00Z", "2026-09-02T10:00Z", "2026-05-04T10:00Z", "2025-01-01T10:00Z"];

        Assert.Equal(backups, Kept(backups, Paris));
    }

    // Received by a clock ahead, then by one set right: the identifiers say which came last.
    [Fact]
    public void The_last_received_is_kept_even_when_the_clock_went_back()
    {
        var start = DateTimeOffset.Parse("2027-06-07T10:00Z", CultureInfo.InvariantCulture);
        var backups = Enumerable.Range(0, 8).Select(i => (Id: Guid.CreateVersion7(start.AddMinutes(i)), At: start.AddDays(70 + (7 * i)))).ToList();
        backups.Add((Guid.CreateVersion7(start.AddMinutes(8)), start));

        Assert.Equal(backups[^7..].Select(b => b.Id).ToHashSet(), BackupRotation.Kept(backups, Paris));
    }

    [Fact]
    public void Nothing_to_keep_of_nothing() => Assert.Empty(BackupRotation.Kept([], Paris));

    private static DateOnly Date(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>What stays, the newest first.</summary>
    private static List<string> Kept(IEnumerable<string> instants, TimeZoneInfo zone)
    {
        var backups = instants.Select(i => (Text: i, At: DateTimeOffset.Parse(i, CultureInfo.InvariantCulture)))
            .Select(b => (Id: Guid.CreateVersion7(b.At), b.Text, b.At)).ToList();
        var kept = BackupRotation.Kept(backups.Select(b => (b.Id, b.At)), zone);
        return [.. backups.Where(b => kept.Contains(b.Id)).OrderByDescending(b => b.At).Select(b => b.Text)];
    }
}
