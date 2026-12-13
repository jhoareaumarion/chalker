using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>The 1RM shown next to a lift; <paramref name="ConvertedFrom"/> is the related lift of a converted one.</summary>
internal sealed record LiftMaxView(OneRepMax Max, string ConvertedFrom);

/// <summary>
/// What the effort pill of a set group shows (#142, ADR 0021): the whole percentage of the 1RM, the fill width in
/// steps of 5 (the CSP forbids inline styles) capped at 100, and the zone.
/// </summary>
internal sealed record SetEffortView(int Percent, int Fill, EffortZone Zone)
{
    /// <summary>Null when the set has no load.</summary>
    public static SetEffortView? Of(int reps, decimal loadKg, OneRepMax max)
    {
        if (SetEffort.PercentOfMax(loadKg, max) is not { } percent || SetEffort.Zone(reps, loadKg, max) is not { } zone)
        {
            return null;
        }

        var fill = (int)Math.Min(100, Math.Round(percent / 5, MidpointRounding.AwayFromZero) * 5);
        return new((int)Math.Round(percent, MidpointRounding.AwayFromZero), fill, zone);
    }

    /// <summary>The CSS class of the zone.</summary>
    public string ZoneClass => Zone switch
    {
        EffortZone.InReserve => "effort-reserve",
        EffortZone.NearMax => "effort-near",
        _ => "effort-beyond",
    };

    /// <summary>The icon of the zone: colour is never the only signal.</summary>
    public string Icon => Zone switch
    {
        EffortZone.InReserve => "i-check",
        EffortZone.NearMax => "i-warn",
        _ => "i-up",
    };

    /// <summary>A 1RM as shown: rounded to 0.5 kg (ADR 0020, rule 6).</summary>
    public static decimal Rounded(decimal loadKg) => Math.Round(loadKg * 2, MidpointRounding.AwayFromZero) / 2;
}
