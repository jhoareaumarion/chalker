using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The instant of a day and a time on the clock of an athlete, when the clocks change too: <see cref="WorkoutMatching.Start"/>.
/// Only changes already decided and past, so that the result does not depend on the version of the time zones.
/// </summary>
internal sealed class WorkoutStarts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        (string Zone, string[] Days)[] changes =
        [
            ("UTC", ["2026-03-29"]),
            ("Europe/Paris", ["2026-03-28", "2026-03-29", "2026-03-30", "2026-10-24", "2026-10-25", "2026-10-26"]),
            ("America/New_York", ["2026-03-08", "2026-11-01"]),
            ("Australia/Lord_Howe", ["2026-04-05", "2026-10-04"]), // half an hour
            ("Europe/Dublin", ["2026-03-29", "2026-10-25"]), // the standard time is the one of the summer
            ("Africa/Casablanca", ["2026-02-15", "2026-03-22"]), // the same, around Ramadan
            ("Asia/Beirut", ["2026-03-29", "2026-10-25"]), // at midnight
            ("Pacific/Kiritimati", ["2026-12-15"]),
            ("Pacific/Pago_Pago", ["2026-12-15"]),
        ];
        foreach (var (zone, days) in changes)
        {
            foreach (var day in days)
            {
                foreach (var time in new[] { "00:00", "00:30", "01:00", "01:30", "01:45", "02:00", "02:15", "02:30", "03:00", "03:30", "23:59" })
                {
                    var session = new MatchedSession(Guid.Empty, DateOnly.Parse(day, CultureInfo.InvariantCulture), TimeOnly.Parse(time, CultureInfo.InvariantCulture), null, false);
                    yield return new($"{day} {time} in {zone}", new { session.PerformedOn, session.PerformedAt, zone }, () => WorkoutMatching.Start(session, TimeZoneInfo.FindSystemTimeZoneById(zone)).ToUniversalTime());
                }
            }
        }
    }
}
