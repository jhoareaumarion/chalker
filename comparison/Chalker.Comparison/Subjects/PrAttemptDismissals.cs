using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>A PR to attempt that the athlete ignored, then ignored again (ADR 0060): <see cref="PrAttemptDismissal"/>.</summary>
internal sealed class PrAttemptDismissals : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        var (movementId, now, later) = (MadeUp.Lift("Clean").Id, MadeUp.Created, MadeUp.Created.AddDays(40));
        yield return new("Ignored, then ignored again", new { movementId, reps = 3, estimateKg = 82.5m, now, higherKg = 87.5m, later }, () =>
        {
            PrAttemptDismissal[] made = [new(movementId, 3, 82.5m, now), new(movementId, 3, 82.5m, now)];
            made[1].Ignore(87.5m, later);
            return made;
        });
    }
}
