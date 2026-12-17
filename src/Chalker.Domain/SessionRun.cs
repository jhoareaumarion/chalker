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
    IReadOnlyList<(QuantityUnit Unit, decimal Value)>? Others = null,
    PartMovement? Line = null,
    StrengthSet? Force = null,
    bool Pair = false,
    bool BetweenParts = false,
    int? MaxSeconds = null);

/// <summary>
/// What was done at a step: its reps and load, when it has them, the seconds held by a loaded hold (#358), and whether
/// a Force set failed (#570), and the reps the athlete had left after a set of the first-PR search (#571).
/// </summary>
public sealed record RunResult(int? Reps, decimal? LoadKg, int? Seconds = null, bool Failed = false, int? RepsInReserve = null);

/// <summary>
/// A Force set the run added after a failed attempt of a PR session (#570): <see cref="After"/> is the index, among
/// <see cref="SessionRun.Steps"/>, of the step it follows.
/// </summary>
public sealed record RunExtra(int After, RunResult Result);

/// <summary>A planned session as the steps to do, derived from its parts and never stored (ADR 0032).</summary>
public static class SessionRun
{
    /// <summary>The most sets a run adds after failed attempts (#570).</summary>
    public const int MaxExtras = 10;

    public static IReadOnlyList<RunStep> Steps(Session session) =>
        [.. session.Parts.OrderBy(p => p.Position).SelectMany(Of)];

    /// <summary>
    /// The steps as the run shows them (#320): <see cref="Steps"/> with a rest after every part but the last, in which
    /// the next one is set up. These rests are the page's only: a step is reported by its index in <see cref="Steps"/>.
    /// </summary>
    public static IReadOnlyList<RunStep> Paced(Session session, int restSeconds = RenfoPlanner.SetupSeconds)
    {
        var parts = Steps(session).GroupBy(s => s.Part).ToList();
        return [.. parts.SelectMany((steps, i) => i == parts.Count - 1
            ? steps
            : steps.Append(new RunStep(steps.Key, RunStepKind.Rest, steps.Key.Times, restSeconds, Seconds: restSeconds, BetweenParts: true)))];
    }

    /// <summary>
    /// Turns a plan into a done session holding what was done (#266, ADR 0032). <paramref name="results"/> is keyed by
    /// the index of a step in <see cref="Steps"/>; a step without one was not done. A plan done as written keeps its
    /// structure. Otherwise each line holds its done sets and each part is done once. False when nothing was done.
    /// </summary>
    public static bool Finish(Session session, IReadOnlyDictionary<int, RunResult> results, DateTime startedAt, DateTimeOffset now, IReadOnlyList<RunExtra>? extras = null)
    {
        var steps = Steps(session);
        var on = DateOnly.FromDateTime(startedAt);
        var at = new TimeOnly(startedAt.Hour, startedAt.Minute);
        var work = Enumerable.Range(0, steps.Count).Where(i => steps[i].Kind != RunStepKind.Rest).ToList();
        var held = results.Where(r => r.Value.Seconds is not null).ToDictionary(r => r.Key, r => r.Value.Seconds!.Value);
        // Only a work set of a Force part can be followed by another attempt.
        extras = [.. (extras ?? []).Where(e => e.After >= 0 && e.After < steps.Count && steps[e.After] is { Kind: RunStepKind.Set, Force: { IsWarmup: false } }).Take(MaxExtras)];
        if (extras.Count == 0 && work.All(i => results.TryGetValue(i, out var r) && r.Reps == steps[i].Reps && r.LoadKg == steps[i].LoadKg && !r.Failed && r.RepsInReserve is null))
        {
            session.Complete(on, at, now, held);
            return true;
        }

        // A set of no rep was not done. An extra set comes right after the step it follows, in the order it was done.
        var done = work.SelectMany(i => (results.TryGetValue(i, out var result) ? [(Step: steps[i], Result: result)] : Array.Empty<(RunStep Step, RunResult Result)>())
                .Concat(extras.Where(e => e.After == i).Select(e => (Step: steps[i], e.Result))))
            .Where(d => d.Step.Reps is null || d.Result.Reps is null or > 0)
            .ToList();
        var parts = session.Parts.OrderBy(p => p.Position)
            .SelectMany(part => Done(part, [.. done.Where(d => d.Step.Part == part)]))
            .ToList();
        if (parts.Count is 0 or > SessionInput.MaxParts)
        {
            return false;
        }

        session.Replace(new SessionInput.Valid(on, at, session.Notes, parts), now, held);
        return true;
    }

    private static IEnumerable<SessionPart> Done(SessionPart part, List<(RunStep Step, RunResult Result)> done)
    {
        if (done.Count == 0)
        {
            yield break;
        }

        if (part is StrengthPart strength)
        {
            foreach (var sets in done.Chunk(StrengthPart.MaxSets))
            {
                var warmups = sets.Select((s, i) => (s.Step.Force!.IsWarmup, i)).Where(s => s.IsWarmup).Select(s => s.i).ToHashSet();
                var failed = sets.Select((s, i) => (s.Result.Failed, i)).Where(s => s.Failed).Select(s => s.i).ToHashSet();
                var reserves = sets.Select((s, i) => (s.Result.RepsInReserve, i)).Where(s => s.RepsInReserve is not null).ToDictionary(s => s.i, s => s.RepsInReserve!.Value);
                var force = new StrengthPart(
                    sets.Select(s => (s.Step.MovementId!.Value, Math.Clamp(s.Result.Reps ?? s.Step.Reps!.Value, 1, StrengthSet.MaxReps), Math.Clamp(s.Result.LoadKg ?? 0, 0, Kilograms.Max))),
                    strength.CapSeconds ?? 0, strength.Note, warmups, failed, strength.FirstPrSearch, reserves);
                yield return Mark(force, part);
            }

            yield break;
        }

        if (part is not AccessoryPart)
        {
            yield return new FreeFormPart(part.Description!);
            yield break;
        }

        var lines = new List<(Guid, IReadOnlyList<(int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?)>)>();
        var endsWithRest = false;
        foreach (var line in part.Lines())
        {
            if (IsRest(line))
            {
                // A rest stands between two lines kept.
                if (lines.Count > 0 && !endsWithRest)
                {
                    lines.Add((line[0].MovementId, [.. line.Select(set => ((int?)null, (IReadOnlyList<(QuantityUnit, decimal, bool)>)[], false, (int?)set.RestSeconds))]));
                    endsWithRest = true;
                }

                continue;
            }

            var sets = done.Where(d => line.Contains(d.Step.Line!)).Select(d => Set(d.Step.Line!, d.Result)).ToList();
            lines.AddRange(sets.Chunk(PartMovement.MaxSets).Select(chunk => (line[0].MovementId, (IReadOnlyList<(int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?)>)chunk)));
            endsWithRest &= sets.Count == 0;
        }

        if (endsWithRest)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var renfo = new AccessoryPart(part.Description);
        renfo.ListMovements(lines.Take(PartMovement.MaxPerPart));
        yield return Mark(renfo, part);
    }

    private static SessionPart Mark(SessionPart done, SessionPart plan)
    {
        done.Repeat(plan.Lines().Count == 0 && plan is AccessoryPart ? plan.Times : 1);
        if (plan.IsWarmup)
        {
            done.MarkWarmup();
        }

        return done;
    }

    /// <summary>A set as done: the planned one with the reps and the load of the result.</summary>
    private static (int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?) Set(PartMovement planned, RunResult result)
    {
        var quantities = planned.OrderedQuantities().Where(q => q.Unit != QuantityUnit.Kg).Select(q => (q.Unit, q.Value, q.Pair)).ToList();
        if (result.LoadKg is { } load && load > 0)
        {
            var pair = planned.Quantities.Any(q => q.Unit == QuantityUnit.Kg && q.Pair);
            quantities.Insert(0, (QuantityUnit.Kg, Math.Min(load, Kilograms.Max), pair));
        }

        int? reps = planned.Reps is null ? null : Math.Clamp(result.Reps ?? planned.Reps.Value, 1, PartMovement.MaxReps);
        return (reps, quantities, planned.IsWarmup, null);
    }

    // A rest may have no time: it is then told by its seeded movement, as nothing else is stored.
    private static bool IsRest(IReadOnlyList<PartMovement> line) =>
        line[0].RestSeconds is not null || line[0].Movement is { IsSeeded: true, Name: "Rest" };

    private static IEnumerable<RunStep> Of(SessionPart part)
    {
        if (part is StrengthPart strength)
        {
            var sets = strength.Sets.OrderBy(s => s.Position).ToList();
            // A Force part has a cap and no rest: its sets share the cap.
            var each = sets.Count > 0 && strength.CapSeconds is { } cap ? cap / sets.Count : RenfoPlanner.SetSeconds;
            return Enumerable.Range(1, part.Times).SelectMany(round =>
                sets.Select(s => new RunStep(part, RunStepKind.Set, round, each, s.MovementId, s.Lift?.Name, s.Reps, s.LoadKg, true, Force: s)));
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
                // A rest line runs like any line (#561): each of its sets in turn, each round.
                if (IsRest(line))
                {
                    steps.AddRange(line.Select(set => new RunStep(part, RunStepKind.Rest, round, set.RestSeconds ?? 0, Seconds: set.RestSeconds)));
                    continue;
                }

                steps.AddRange(line.Select(set => Set(part, round, set)));
            }
        }

        // Nothing follows the last round: its closing rests are not ones.
        while (steps.Count > 1 && steps[^1].Kind == RunStepKind.Rest)
        {
            steps.RemoveAt(steps.Count - 1);
        }

        // The warm-up is planned as its ten minutes: what its timed steps leave is shared by its other sets.
        if (part.IsWarmup)
        {
            var open = steps.Count(s => s.Kind == RunStepKind.Set);
            var each = open == 0 ? 0 : Math.Max(0, RenfoPlanner.WarmupSeconds - steps.Where(s => s.Kind != RunStepKind.Set).Sum(s => s.Cost)) / open;
            steps = [.. steps.Select(s => s.Kind == RunStepKind.Set ? s with { Cost = each } : s)];
        }
        return steps;
    }

    private static RunStep Set(SessionPart part, int round, PartMovement set)
    {
        var quantities = set.OrderedQuantities().ToList();
        var seconds = quantities.Where(q => q.Unit is QuantityUnit.Second or QuantityUnit.Minute)
            .Select(q => (int?)(int)(q.Value * (q.Unit == QuantityUnit.Minute ? 60 : 1))).FirstOrDefault();
        int? most = null;
        // A carry or a loaded hold of a Renfo has its load on its line, which takes one quantity: it is timed all the same.
        if (seconds is null && set.Reps is null && RenfoPlanner.LoadedHolds.Contains(set.Movement?.Name) && part is AccessoryPart
            && quantities.All(q => q.Unit == QuantityUnit.Kg))
        {
            // Planned for 30 s, held for up to 45: the run records how long, to judge the load (#358).
            seconds = RenfoPlanner.HoldSeconds;
            most = RenfoPlanner.MaxHoldSeconds;
        }

        var load = quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg);
        return new RunStep(
            part,
            seconds is null ? RunStepKind.Set : RunStepKind.Timed,
            round,
            seconds ?? RenfoPlanner.SetSeconds,
            set.MovementId,
            set.Movement?.Name,
            set.Reps,
            load?.Value,
            load is not null || set.Movement?.IsLift == true,
            seconds,
            [.. quantities.Where(q => q.Unit is not (QuantityUnit.Kg or QuantityUnit.Second or QuantityUnit.Minute)).Select(q => (q.Unit, q.Value))],
            set,
            Pair: load?.Pair ?? false,
            MaxSeconds: most);
    }
}
