namespace Chalker.Domain;

/// <summary>What a step of a run asks for (#265, ADR 0032).</summary>
public enum RunStepKind
{
    /// <summary>A set the athlete says done.</summary>
    Set,

    /// <summary>An effort of a given time.</summary>
    Timed,

    Rest,

    /// <summary>A part with a text only: done or not.</summary>
    Free,
}

/// <summary>
/// One step of a run, in the order it is done. <see cref="Round"/> counts from 1. <see cref="Cost"/> is the time the
/// step is planned to take, in seconds.
/// </summary>
public sealed record RunStep(
    SessionPart Part,
    RunStepKind Kind,
    int Round,
    int Cost,
    Guid? MovementId = null,
    string? Movement = null,
    int? Reps = null,
    decimal? LoadKg = null,
    bool Loadable = false,
    int? Seconds = null,
    IReadOnlyList<(QuantityUnit Unit, decimal Value)>? Others = null);

/// <summary>A planned session as the steps to do, derived from its parts and never stored (ADR 0032).</summary>
public static class SessionRun
{
    public static IReadOnlyList<RunStep> Steps(Session session) =>
        [.. session.Parts.OrderBy(p => p.Position).SelectMany(Of)];

    private static IEnumerable<RunStep> Of(SessionPart part)
    {
        if (part is StrengthPart strength)
        {
            var sets = strength.Sets.OrderBy(s => s.Position).ToList();
            // A Force part has a cap and no rest: its sets share the cap.
            var each = sets.Count > 0 && strength.CapSeconds is { } cap ? cap / sets.Count : RenfoPlanner.SetSeconds;
            return sets.Select(s => new RunStep(part, RunStepKind.Set, 1, each, s.MovementId, s.Lift?.Name, s.Reps, s.LoadKg, true));
        }

        var lines = part.Lines();
        if (lines.Count == 0)
        {
            return [new RunStep(part, RunStepKind.Free, 1, 0)];
        }

        var steps = new List<RunStep>();
        for (var round = 1; round <= part.Times; round++)
        {
            foreach (var line in lines)
            {
                if (line[0].RestSeconds is { } rest)
                {
                    steps.Add(new RunStep(part, RunStepKind.Rest, round, rest, Seconds: rest));
                    continue;
                }

                steps.AddRange(line.Select(set => Set(part, round, set)));
            }
        }

        // Nothing follows the last round: its closing rest is not one.
        if (steps.Count > 1 && steps[^1].Kind == RunStepKind.Rest)
        {
            steps.RemoveAt(steps.Count - 1);
        }

        // A working part takes a minute to set up; the warm-up is planned as its minutes only.
        if (!part.IsWarmup)
        {
            steps[0] = steps[0] with { Cost = steps[0].Cost + RenfoPlanner.SetupSeconds };
        }

        return steps;
    }

    private static RunStep Set(SessionPart part, int round, PartMovement set)
    {
        var quantities = set.OrderedQuantities().ToList();
        var seconds = quantities.Where(q => q.Unit is QuantityUnit.Second or QuantityUnit.Minute)
            .Select(q => (int?)(int)(q.Value * (q.Unit == QuantityUnit.Minute ? 60 : 1))).FirstOrDefault();
        var load = quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg);
        return new RunStep(
            part,
            seconds is null ? RunStepKind.Set : RunStepKind.Timed,
            round,
            seconds ?? (part.IsWarmup ? RenfoPlanner.WarmupSetSeconds : RenfoPlanner.SetSeconds),
            set.MovementId,
            set.Movement?.Name,
            set.Reps,
            load?.Value,
            load is not null || set.Movement?.IsLift == true,
            seconds,
            [.. quantities.Where(q => q.Unit is not (QuantityUnit.Kg or QuantityUnit.Second or QuantityUnit.Minute)).Select(q => (q.Unit, q.Value))]);
    }
}
