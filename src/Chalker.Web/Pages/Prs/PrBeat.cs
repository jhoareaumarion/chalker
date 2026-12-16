using System.Globalization;
using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>Where the load to beat of a lift at a rep count comes from.</summary>
internal enum BeatKind
{
    /// <summary>The athlete's own record at that rep count.</summary>
    Pr,

    /// <summary>The athlete's other records, as ADR 0020 converts them.</summary>
    Estimate,

    /// <summary>Nothing to go on.</summary>
    None,
}

/// <summary>
/// What an athlete has to beat on a lift at a rep count, for a PR session (#546, ADR 0045). The estimate is the 1RM of
/// ADR 0020 (<see cref="OneRepMaxes.Of"/>), taken back to the rep count by the same Epley formula and rounded down to
/// 2.5 kg; the links across lifts of <c>lift-links.md</c> and the ramp are #547's.
/// </summary>
internal sealed record Beat(BeatKind Kind, decimal LoadKg, DateOnly? Date)
{
    /// <summary>The empty bar, which a lift with nothing to go on starts from.</summary>
    public const decimal Bar = 20m;

    private const decimal Step = 2.5m;

    /// <summary>
    /// The load the session aims at: a PR plus 2.5 % rounded to 2.5 kg, at least 2.5 kg more (<c>pr-attempts.md</c>);
    /// the estimate itself; the bar for a lift with nothing to go on.
    /// </summary>
    public decimal Target => Kind switch
    {
        BeatKind.Pr => Math.Max(Math.Round(LoadKg * 1.025m / Step, MidpointRounding.AwayFromZero) * Step, LoadKg + Step),
        BeatKind.Estimate => LoadKg,
        _ => Bar,
    };

    public static Beat Of(Movement lift, int reps, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, MovementCatalogue catalogue, DateOnly today)
    {
        if (PrRules.CurrentPr(records.Where(r => r.MovementId == lift.Id && r.Reps == reps && r.PerformedOn <= today)) is { } pr)
        {
            return new(BeatKind.Pr, pr.LoadKg, pr.PerformedOn);
        }

        if (OneRepMaxes.Of(lift.Id, records, catalogue.RatiosFor(lift, lifts), today) is { } max)
        {
            var load = Math.Floor((reps == 1 ? max.LoadKg : max.LoadKg * 30 / (30 + reps)) / Step) * Step;
            return new(BeatKind.Estimate, Math.Max(load, Bar), null);
        }

        return new(BeatKind.None, 0, null);
    }
}

/// <summary>The words of a <see cref="Beat"/> (#546), from the resource file.</summary>
internal static class BeatText
{
    /// <summary>« À battre : 105 kg, le 14 nov. 2026 », or the estimate it comes from, or that the session starts from the bar.</summary>
    public static string Line(IStringLocalizer<Resources.Prs> t, IStringLocalizer<Resources.Common> common, Beat beat, int reps) => beat.Kind switch
    {
        BeatKind.Pr => t["Session.Beat.Pr", Kg(beat.LoadKg), beat.Date!.Value.ToString(common["Date.Short"], CultureInfo.CurrentCulture)].Value,
        BeatKind.Estimate => t["Session.Beat.Estimate", reps, Kg(beat.LoadKg)].Value,
        _ => t["Session.Beat.None"].Value,
    };

    public static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);
}
