namespace Chalker.Web.Operations;

/// <summary>The heart rate sensor of Polar workouts (#904, ADR 0061 section 3).</summary>
internal static class PolarSensors
{
    /// <summary>
    /// The switch of « Déduire automatiquement »: whether a Polar workout without RR intervals counts as measured at the
    /// wrist. Off until #861 (the owner's first real workout) confirms that RR intervals appear with the chest strap and
    /// not with the wrist: Polar's settings then hide the option, and a workout without RR intervals has an unknown
    /// source unless the athlete chose one. Set to true when #861 confirms it; nothing else changes.
    /// </summary>
    public static bool NoRrMeansWrist => false;
}
