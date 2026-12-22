using Chalker.Domain;

namespace Chalker.Web.Pages;

/// <summary>A session on a card of « À faire » (#1004, ADR 0064 section 2), summed up as of <paramref name="Today"/>.</summary>
internal sealed record ToDoCard(Sessions.IndexModel.Row Row, DateOnly Today)
{
    public const int Shown = 3;

    /// <summary>
    /// The line of movements of a plan: the warm-up left out, the lifts of the Force parts first, then the other movements
    /// in the order of the session, each once; at most <see cref="Shown"/> names, the rest counted. No sets, reps or
    /// loads: the session page holds them.
    /// </summary>
    public static (IReadOnlyList<string> Names, int More) Movements(IEnumerable<SessionPart> parts)
    {
        var counted = parts.Where(p => !(p.CanBeWarmup && p.IsWarmup)).ToList();
        var lifts = counted.OfType<StrengthPart>()
            .SelectMany(force => force.LiftIds().Where(id => force.SetsOf(id).Any(s => !s.IsWarmup)).Select(id => Sessions.PartText.LiftName(force, id)));
        var others = counted.Where(p => p is not StrengthPart)
            .SelectMany(p => p.Lines().Where(line => line[0].Movement is not null && line.Any(s => !s.IsWarmup)).Select(line => line[0].Movement!.Name));
        var names = lifts.Concat(others).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return ([.. names.Take(Shown)], Math.Max(0, names.Count - Shown));
    }
}
