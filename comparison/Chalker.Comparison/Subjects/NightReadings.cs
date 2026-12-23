using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The nights against the athlete's own usual values, and what they suggest (ADR 0061 section 5): <see cref="NightBands"/>.
/// The RMSSD goes through a logarithm and an exponential, whose last bits differ from one system to another: its numbers
/// are given to 9 decimals. What is decided from them is compared as it is.
/// </summary>
internal sealed class NightReadings : Subject
{
    // The baseline alternates 60 × e^±0.1: a mean of ln 60, and this standard deviation.
    private static readonly double Sd = Math.Sqrt(28 * 0.01 / 27);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No night", []);
        yield return Of("Five weeks of nights", MadeUpNights.Days(0, 35));
        yield return Of("Five weeks of nights in any order", MadeUpNights.Days(0, 35).OrderBy(n => n.WakeDate.Day).ThenBy(n => n.WakeDate));
        yield return Of("Five weeks of nights, in Montreal", MadeUpNights.Days(0, 35), "America/Montreal");

        // On each side of half a standard deviation and of one.
        foreach (var (deviations, name) in new[] { (1.0, "above"), (0, "at"), (-0.499, "just within"), (-0.501, "just out of"), (-0.999, "half to one below"), (-1.001, "just more than one below"), (-2.0, "far below") })
        {
            yield return Of($"The RMSSD {name} the usual values", Alternating(60 * Math.Exp(deviations * Sd)));
            yield return Of($"The RMSSD {name} the usual values, after a short night", Alternating(60 * Math.Exp(deviations * Sd), 18000));
        }

        // Under 85 % of the median of 27000 s, 22950, or under 6 hours, 21600.
        foreach (var seconds in new[] { 22951, 22950, 22949, 21600, 21599 })
        {
            yield return Of($"A last night of {seconds} s, usually 27000", Alternating(60, seconds));
        }

        // Usually 6 h 30: 85 % is 19890 s, under the 6 hours that count for a Polar only.
        foreach (var provider in new[] { "polar", "garmin" })
        {
            foreach (var seconds in new[] { 21600, 21599, 19890, 19889 })
            {
                yield return Of($"A last night of {seconds} s, usually 23400, on a {provider}", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, i % 2 == 0 ? 66 : 55, seconds: i == 0 ? seconds : 23400, provider: provider)));
            }
        }

        foreach (var (recent, baseline) in new[] { (3, 28), (4, 14), (7, 13), (7, 14), (7, 3), (2, 0), (0, 20) })
        {
            yield return Of($"{recent} recent nights and {baseline} before them", MadeUpNights.Days(7 - recent, recent + baseline));
        }

        yield return Of("The recent nights and the baseline at their limits", [.. MadeUpNights.Days(3, 11), MadeUpNights.Usual(20), .. MadeUpNights.Days(29, 6)]);
        yield return Of("A night older than the baseline is not read", [.. MadeUpNights.Days(0, 7), .. MadeUpNights.Days(8, 13), .. MadeUpNights.Days(20, 1), MadeUpNights.Of(34, 60), MadeUpNights.Of(35, 500)]);
        yield return Of("Three recent nights have an RMSSD", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, i is >= 3 and < 7 ? null : 50 + i)));
        yield return Of("No night has an RMSSD", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, null)));
        yield return Of("Too few nights have a heart rate", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, i < 4 ? null : 52)));
        yield return Of("Nothing varies: 1 ms, whose logarithm is 0", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 1, 50)));
        yield return Of("Nights after today are not read", [.. MadeUpNights.Days(-3, 3, i => MadeUpNights.Of(i, 5)), .. MadeUpNights.Days(0, 35)]);

        yield return Of("No night today", MadeUpNights.Days(1, 34));
        yield return Of("Nights without a duration", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i is 2 or 9 ? 0 : 27000)));
        yield return Of("The last night has no duration", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i == 0 ? 0 : 27000)));
        yield return Of("13 nights before the last have a duration", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i <= 13 ? 27000 : 0)));
        yield return Of("14 nights before the last have a duration", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i <= 14 ? 27000 : 0)));
        yield return Of("The usual night is a median: a half goes down", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i % 2 == 0 ? 27000 : 27001, bedtime: i % 2 == 0 ? 0 : 15)));
        // The span of a night goes to the even minute: 465.5 minutes give 466, 466.5 too.
        yield return Of("Nights that last half a minute more", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, seconds: i % 2 == 0 ? 27000 : 27060)));
        yield return Of("A bedtime at noon, and one just before", MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, 50 + i, bedtime: i == 1 ? -720 : i == 2 ? -721 : 0)));

        foreach (var missing in new[] { 13, 14 })
        {
            yield return Of($"{missing} nights in a row without data", [.. MadeUpNights.Days(0, 7), .. MadeUpNights.Days(7 + missing, 28)]);
            yield return Of($"No night for the last {missing}", MadeUpNights.Days(missing, 28));
        }

        yield return Of("Another watch until 16 days ago", MadeUpNights.Days(0, 35, i => MadeUpNights.Usual(i, i > 15 ? "garmin" : "polar")));
        yield return Of("Another watch on a single night that this one missed", [.. MadeUpNights.Days(0, 10), MadeUpNights.Usual(10, "garmin"), .. MadeUpNights.Days(11, 24)]);
        yield return Of("Another watch worn the same nights", [.. MadeUpNights.Days(0, 35), .. MadeUpNights.Days(8, 5, i => MadeUpNights.Usual(i, "garmin"))]);
        foreach (var (old, recent) in new[] { ("garmin", "polar"), ("polar", "garmin") })
        {
            var both = MadeUpNights.Days(0, 35, i => MadeUpNights.Usual(i, old)).Concat(MadeUpNights.Days(0, 10, i => MadeUpNights.Of(i, 90, provider: recent))).ToList();
            yield return Of($"A new {recent} beside the {old}, both last night", both);
            yield return Of($"A new {recent}, the {old} left aside last night", both.Where(n => n.Provider == recent || n.WakeDate != MadeUpNights.Today));
            yield return Of($"As many nights in the baseline, more recent ones on the {old}", [.. MadeUpNights.Days(0, 7, i => MadeUpNights.Usual(i, old)), MadeUpNights.Usual(0, recent)]);
        }

        yield return Of("Two watches that gave the same nights", [.. MadeUpNights.Days(0, 21), .. MadeUpNights.Days(0, 21, i => MadeUpNights.Of(i, 80, provider: "garmin"))]);
    }

    /// <summary>28 nights that alternate around 60 ms, then 7 at a value, the last one of a duration.</summary>
    private static IEnumerable<Night> Alternating(double recent, int lastSeconds = 27000) =>
        MadeUpNights.Days(0, 35, i => MadeUpNights.Of(i, i < 7 ? recent : 60 * Math.Exp(i % 2 == 0 ? -0.1 : 0.1), seconds: i == 0 ? lastSeconds : 27000));

    private static Case Of(string name, IEnumerable<Night> given, string zone = "Europe/Paris")
    {
        var (nights, today) = (given.ToList(), MadeUpNights.Today);
        return new(name, new { nights, today, zone }, () => new
        {
            reading = NightBands.Read(nights, today, TimeZoneInfo.FindSystemTimeZoneById(zone)) is { } r ? r with { Rmssd = Rounded(r.Rmssd) } : null,
            wait = NightBands.Wait(nights, today),
            followed = NightBands.Followed(nights, today),
        });
    }

    private static NightBand Rounded(NightBand band) => new(Round(band.Value), Round(band.Gap), Round(band.Low), Round(band.High), Round(band.Deviations));

    /// <summary>To 9 decimals, without the sign of a zero.</summary>
    public static double Round(double value) => Math.Round(value * 1e9) / 1e9 + 0;
}
