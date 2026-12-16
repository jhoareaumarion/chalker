namespace Chalker.Domain;

/// <summary>How much two lifts interfere (ADR 0045): the same movement, or only a related one.</summary>
public enum InterferenceLevel
{
    /// <summary>Shown « Peut gêner »: related movements.</summary>
    Moderate,

    /// <summary>Shown « Gêne »: the same movement, or one the other contains.</summary>
    Strong,
}

/// <summary>
/// Why two lifts interfere: a resource key (<c>same-squat</c>, <c>contains-squat</c>, <c>related-squat-hinge</c>, <c>leg-drive</c>…),
/// and for a containment the lift that contains the pattern.
/// </summary>
public sealed record Interference(InterferenceLevel Level, string Reason, string? Container = null);

/// <summary>
/// Whether two lifts interfere when maxed in one session, and why (ADR 0045, <c>lift-interference.md</c>). The levels
/// are an ordering by similarity of movement, not a measured loss.
/// </summary>
public static class LiftInterference
{
    /// <summary>The reasons an explicit pair of the seed may give.</summary>
    public static readonly IReadOnlyList<string> ExplicitReasons = ["leg-drive", "overhead-squat-position"];

    /// <summary>
    /// The interference of two lifts, or null for none or for a lift without a pattern. Strong: the same pattern, a
    /// pattern one of them contains, or a strong explicit pair; moderate: the related patterns, or a moderate explicit
    /// pair. Two contained patterns are never compared. The strongest rule gives the reason.
    /// </summary>
    public static Interference? Between(SeedMovement a, SeedMovement b)
    {
        if (a.Pattern is not { } pa || b.Pattern is not { } pb || Movement.KeyOf(a.Name) == Movement.KeyOf(b.Name))
        {
            return null;
        }

        if (pa == pb)
        {
            return new(InterferenceLevel.Strong, $"same-{pa}");
        }

        if (b.Contains.Contains(pa))
        {
            return new(InterferenceLevel.Strong, $"contains-{pa}", b.Name);
        }

        if (a.Contains.Contains(pb))
        {
            return new(InterferenceLevel.Strong, $"contains-{pb}", a.Name);
        }

        var named = Named(a, b) ?? Named(b, a);
        if (named is { Level: "strong" })
        {
            return new(InterferenceLevel.Strong, named.Reason!);
        }

        return Related(pa, pb) is { } related
            ? new(InterferenceLevel.Moderate, related)
            : named is null ? null : new(InterferenceLevel.Moderate, named.Reason!);
    }

    private static ExplicitInterference? Named(SeedMovement lift, SeedMovement other) =>
        lift.InterferesWith.FirstOrDefault(p => Movement.KeyOf(p.Lift ?? "") == Movement.KeyOf(other.Name));

    /// <summary>The reason of two related patterns (the moderate cells of the pair table), or null.</summary>
    private static string? Related(string a, string b)
    {
        var pair = new[] { a, b }.Order(StringComparer.Ordinal).ToArray();
        return (pair[0], pair[1]) switch
        {
            ("hinge", "squat") => "related-squat-hinge",
            ("clean", "squat") or ("snatch", "squat") => "related-squat-pull",
            ("clean", "hinge") or ("hinge", "snatch") => "related-hinge-pull",
            ("clean", "snatch") => "related-clean-snatch",
            ("jerk", "overhead-press") => "related-press-jerk",
            ("horizontal-press", "overhead-press") => "related-press-bench",
            _ => null,
        };
    }
}
