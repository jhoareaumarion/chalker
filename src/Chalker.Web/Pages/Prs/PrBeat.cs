using System.Globalization;
using Chalker.Domain;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>Where the load to beat of a lift at a rep count comes from.</summary>
internal enum BeatKind
{
    /// <summary>The athlete's own record at that rep count.</summary>
    Pr,

    /// <summary>An estimate from the athlete's other records or lifts.</summary>
    Estimate,

    /// <summary>Nothing to go on.</summary>
    None,
}

/// <summary>
/// What an athlete has to beat on a lift at a rep count, for a PR session (#546, ADR 0045): their PR, or the estimate of
/// <see cref="LiftEstimates"/>. The picker and the plan page both read it, so that they agree. The sets and the target are
/// <see cref="PrAttempts"/>.
/// </summary>
internal sealed record Beat(BeatKind Kind, decimal LoadKg, DateOnly? Date, LiftEstimate? Estimate = null)
{
    public static Beat Of(Movement lift, int reps, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, MovementCatalogue catalogue, DateOnly today)
    {
        if (PrRules.CurrentPr(records.Where(r => r.MovementId == lift.Id && r.Reps == reps && r.PerformedOn <= today)) is { } pr)
        {
            return new(BeatKind.Pr, pr.LoadKg, pr.PerformedOn);
        }

        return LiftEstimates.Of(lift, reps, lifts, records, catalogue, today) is { } estimate
            ? new(BeatKind.Estimate, estimate.LoadKg, null, estimate)
            : new(BeatKind.None, 0, null);
    }
}

/// <summary>The words of a <see cref="Beat"/> (#546), from the resource file.</summary>
internal static class BeatText
{
    /// <summary>« À battre : 105 kg, le 14 nov. 2026 », or the estimate it comes from, or that the session starts from the bar.</summary>
    public static string Line(IStringLocalizer<Resources.Prs> t, IStringLocalizer<Resources.Common> common, Beat beat, int reps) => beat.Kind switch
    {
        BeatKind.Pr => t["Session.Beat.Pr", Kg(beat.LoadKg), beat.Date!.Value.ToString(common["Date.Short"], CultureInfo.CurrentCulture)].Value,
        BeatKind.Estimate => beat.Estimate!.FromAnotherLift
            ? t["Session.Beat.Estimate", reps, Kg(beat.LoadKg), beat.Estimate.From.Name].Value
            : t["Session.Beat.Estimate.Own", reps, Kg(beat.LoadKg), beat.Estimate.FromReps].Value,
        _ => t["Session.Beat.None"].Value,
    };

    public static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);
}
