namespace Chalker.Comparison.Subjects;

/// <summary>
/// The day and the time of an instant for an athlete (ADR 0043), as Clock works them out on the site: around midnight, in
/// zones on both sides of UTC, and when the clocks change.
/// </summary>
internal sealed class LocalTimes : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        string[] instants =
        [
            "2026-12-23T22:59:59Z", "2026-12-23T23:00:00Z", // midnight in Paris
            "2026-06-30T21:59:59Z", "2026-06-30T22:00:00Z", // midnight in Paris, in summer
            "2026-12-31T23:59:59Z", "2027-01-01T00:00:00Z",
            "2026-03-29T00:59:59Z", "2026-03-29T01:00:00Z", // Paris goes from 2:00 to 3:00
            "2026-10-25T00:30:00Z", "2026-10-25T01:30:00Z", // 2:30 twice in Paris
            "2028-02-29T12:00:00Z",
        ];
        foreach (var zone in new[] { "Europe/Paris", "UTC", "America/Montreal", "Indian/Reunion", "Asia/Kolkata", "Pacific/Auckland", "Pacific/Kiritimati", "Pacific/Pago_Pago" })
        {
            foreach (var text in instants)
            {
                var instant = DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
                yield return new($"{text} in {zone}", new { instant, zone }, () =>
                {
                    var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(zone));
                    return new { day = DateOnly.FromDateTime(local.DateTime), time = TimeOnly.FromDateTime(local.DateTime) };
                });
            }
        }
    }
}
