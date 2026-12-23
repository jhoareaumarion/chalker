using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Whether two lifts interfere in one session, and why (ADR 0045): <see cref="LiftInterference"/>.</summary>
internal sealed class LiftInterferences : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        SeedMovement[] lifts = [.. MadeUp.Movements.All.Where(m => m.IsLift)];
        foreach (var lift in lifts)
        {
            yield return new($"{lift.Name}, with every lift", new { lift = lift.Name }, () => lifts.Select(other => LiftInterference.Between(lift, other)));
        }

        yield return Of("A lift without a pattern", Lift("One", null), Lift("Two", "squat"));
        yield return Of("A lift without a pattern, named by the other", Lift("One", null, pairs: new ExplicitInterference("Two", "strong", "leg-drive")), Lift("Two", "squat"));
        yield return Of("Two names that differ by their capitals and spaces", Lift("One", "squat"), Lift(" ONE ", "squat"));
        yield return Of("The same pattern before one contained", Lift("One", "squat", ["squat"]), Lift("Two", "squat", ["squat"]));
        yield return Of("Each contains the pattern of the other", Lift("One", "squat", ["jerk"]), Lift("Two", "jerk", ["squat"]));
        yield return Of("The same pattern contained in both", Lift("One", "horizontal-press", ["squat"]), Lift("Two", "hinge", ["squat"]));
        yield return Of("A strong pair by name before related patterns", Lift("One", "squat"), Lift("Two", "hinge", pairs: new ExplicitInterference(" one ", "strong", "leg-drive")));
        yield return Of("Related patterns before a moderate pair by name", Lift("One", "squat"), Lift("Two", "hinge", pairs: new ExplicitInterference("ONE", "moderate", "leg-drive")));
        yield return Of("A moderate pair by name", Lift("One", "squat"), Lift("Two", "jerk", pairs: new ExplicitInterference("One", "moderate", "overhead-squat-position")));
        yield return Of("Named by both, each its own way", Lift("One", "squat", pairs: new ExplicitInterference("Two", "moderate", "leg-drive")), Lift("Two", "jerk", pairs: new ExplicitInterference("One", "strong", "overhead-squat-position")));
        yield return Of("The first pair of the name", Lift("One", "squat", pairs: [new(null, "strong", "leg-drive"), new("Two", "moderate", "leg-drive"), new("Two", "strong", "overhead-squat-position")]), Lift("Two", "jerk"));
        yield return Of("Contained before a pair by name", Lift("One", "squat", pairs: new ExplicitInterference("Two", "strong", "leg-drive")), Lift("Two", "jerk", ["squat"]));
        string[] patterns = ["squat", "hinge", "horizontal-press", "overhead-press", "jerk", "clean", "snatch"];
        foreach (var pattern in patterns)
        {
            SeedMovement[] others = [.. patterns.Select(p => Lift("Two", p))];
            yield return new($"The pattern {pattern}, with every pattern", new { a = Lift("One", pattern), others }, () => others.Select(b => LiftInterference.Between(Lift("One", pattern), b)));
        }
    }

    private static SeedMovement Lift(string name, string? pattern, string[]? contains = null, params ExplicitInterference[] pairs) =>
        new(name, true, "squat", null, new MuscleLevels([], [], []), Pattern: pattern, Contains: contains, InterferesWith: pairs);

    private static Case Of(string name, SeedMovement a, SeedMovement b) => new(name, new { a, b }, () => new { forward = LiftInterference.Between(a, b), backward = LiftInterference.Between(b, a) });
}
