using DoneSet = (int? Reps, System.Collections.Generic.IReadOnlyList<(Chalker.Domain.QuantityUnit Unit, decimal Value, bool Pair)> Quantities, bool Warmup, int? RestSeconds);
using DoneLine = (System.Guid MovementId, System.Collections.Generic.IReadOnlyList<(int? Reps, System.Collections.Generic.IReadOnlyList<(Chalker.Domain.QuantityUnit Unit, decimal Value, bool Pair)> Quantities, bool Warmup, int? RestSeconds)> Sets);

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

    /// <summary>
    /// An AMRAP, a For Time or an EMOM, done with the box's clock (ADR 0049): done or not, its score asked at the end of
    /// the run.
    /// </summary>
    Wod,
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
    int? MaxSeconds = null,
    bool BetweenSets = false);

/// <summary>
/// What was done at a step: its reps and load, when it has them, the seconds held by a loaded hold (#358), and whether
/// a Force set failed (#570), and the reps the athlete had left after a set of the first-PR search (#571).
/// </summary>
public sealed record RunResult(int? Reps, decimal? LoadKg, int? Seconds = null, bool Failed = false, int? RepsInReserve = null, RunVariant? Variant = null);

/// <summary>
/// The movement of a ladder a set was done with in place of the planned one (#305): the set keeps its reps, has no load,
/// and a box movement takes the athlete's default box height.
/// </summary>
public sealed record RunVariant(Guid MovementId, decimal? BoxCm);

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

    /// <summary>An AMRAP, a For Time or an EMOM: one step of a run, whose score is asked at its end (ADR 0049).</summary>
    public static bool IsWod(SessionPart part) => part is AmrapPart or ForTimePart or EmomPart;

    /// <summary>
    /// The rounds a part is done in, counted through its blocks (#746): what a run says of a Renfo, "round 4 of 5". A WOD
    /// repeated is done <see cref="SessionPart.Times"/> times.
    /// </summary>
    public static int Rounds(SessionPart part) => part is AccessoryPart ? part.Blocks().Sum(block => block.Rounds) : part.Times;

    /// <summary>A set of reps of a Renfo can be scaled up or down along a ladder of the catalogue (#305).</summary>
    public static bool CanScale(RunStep step) => step is { Kind: RunStepKind.Set, Reps: not null, Movement: not null, Part: AccessoryPart { IsWarmup: false } };

    public static IReadOnlyList<RunStep> Steps(Session session) =>
        [.. session.Parts.OrderBy(p => p.Position).SelectMany(Of)];

    /// <summary>
    /// The steps as the run shows them (#320): <see cref="Steps"/> with a rest after every part but the last, in which
    /// the next one is set up: the one the athlete planned there (#747), else <paramref name="restSeconds"/>; and those of <paramref name="forceRests"/> between the sets of a Force part (#711). These
    /// rests are the page's only: a step is reported by its index in <see cref="Steps"/>.
    /// </summary>
    public static IReadOnlyList<RunStep> Paced(Session session, int restSeconds = RenfoPlanner.SetupSeconds, Func<StrengthPart, IReadOnlyList<int>?>? forceRests = null)
    {
        var parts = Steps(session).GroupBy(s => s.Part)
            .Select(g => (g.Key, Steps: g.Key is StrengthPart force && forceRests?.Invoke(force) is { } rests ? Rested(force, [.. g], rests) : [.. g]))
            .ToList();
        return [.. parts.SelectMany((steps, i) => i == parts.Count - 1
            ? steps.Steps
            : steps.Steps.Append(Between(steps.Key, PlannedRest(session, steps.Key, parts[i + 1].Key) ?? restSeconds)))];
    }

    private static RunStep Between(SessionPart part, int seconds) =>
        new(part, RunStepKind.Rest, part.Times, seconds, Seconds: seconds, BetweenParts: true);

    /// <summary>The rest planned between two parts that follow one another in a run (#747), null without one; two in a row are one.</summary>
    private static int? PlannedRest(Session session, SessionPart before, SessionPart after)
    {
        var rests = session.Parts.OfType<RestPart>().Where(r => r.Position > before.Position && r.Position < after.Position).ToList();
        return rests.Count == 0 ? null : rests.Sum(r => r.RestSeconds);
    }

    // The cap of the part holds its rests too: the sets share what the rests leave, each of them at least a set's time.
    private static List<RunStep> Rested(StrengthPart part, List<RunStep> sets, IReadOnlyList<int> rests)
    {
        var each = part.CapSeconds is { } cap ? Math.Max(RenfoPlanner.SetSeconds, (cap - rests.Sum()) / sets.Count) : RenfoPlanner.SetSeconds;
        return [.. sets.SelectMany((set, i) => i < rests.Count
            ? [set with { Cost = each }, new RunStep(part, RunStepKind.Rest, set.Round, rests[i], Seconds: rests[i], BetweenSets: true)]
            : new[] { set with { Cost = each } })];
    }

    /// <summary>
    /// Turns a plan into a done session holding what was done (#266, ADR 0032). <paramref name="results"/> is keyed by
    /// the index of a step in <see cref="Steps"/>; a step without one was not done. A plan done as written keeps its
    /// structure. Otherwise a superset keeps its rounds as they were done (#824), and each line of any other part holds its done
    /// sets, the part being done once. False when nothing was done.
    /// A WOD part done keeps its type, prescription and lines with the score of <paramref name="scores"/>, keyed by its
    /// position, a part of its type checked by <see cref="SessionInput.Score"/> (ADR 0049); false when one has none.
    /// </summary>
    public static bool Finish(Session session, IReadOnlyDictionary<int, RunResult> results, DateTime startedAt, DateTimeOffset now, IReadOnlyList<RunExtra>? extras = null, IReadOnlyDictionary<int, SessionPart>? scores = null)
    {
        var steps = Steps(session);
        scores ??= new Dictionary<int, SessionPart>();
        var wods = Enumerable.Range(0, steps.Count).Where(i => steps[i].Kind == RunStepKind.Wod && results.ContainsKey(i)).Select(i => steps[i].Part).ToList();
        if (wods.Any(part => !scores.TryGetValue(part.Position, out var score) || score.GetType() != part.GetType() || !score.HasScore))
        {
            return false;
        }

        var on = DateOnly.FromDateTime(startedAt);
        var at = new TimeOnly(startedAt.Hour, startedAt.Minute);
        var work = Enumerable.Range(0, steps.Count).Where(i => steps[i].Kind != RunStepKind.Rest).ToList();
        var held = results.Where(r => r.Value.Seconds is not null).ToDictionary(r => r.Key, r => r.Value.Seconds!.Value);
        // Only a work set of a Force part can be followed by another attempt.
        extras = [.. (extras ?? []).Where(e => e.After >= 0 && e.After < steps.Count && steps[e.After] is { Kind: RunStepKind.Set, Force: { IsWarmup: false } }).Take(MaxExtras)];
        if (extras.Count == 0 && work.All(i => results.TryGetValue(i, out var r) && r.Reps == steps[i].Reps && r.LoadKg == steps[i].LoadKg && !r.Failed && r.RepsInReserve is null && r.Variant is null))
        {
            foreach (var wod in wods)
            {
                wod.TakeScore(scores[wod.Position]);
            }

            session.Complete(on, at, now, held);
            return true;
        }

        // A set of no rep was not done. An extra set comes right after the step it follows, in the order it was done.
        var done = work.SelectMany(i => (results.TryGetValue(i, out var result) ? [(Step: steps[i], Result: result)] : Array.Empty<(RunStep Step, RunResult Result)>())
                .Concat(extras.Where(e => e.After == i).Select(e => (Step: steps[i], e.Result))))
            .Where(d => d.Step.Reps is null || d.Result.Reps is null or > 0)
            .ToList();
        var parts = session.Parts.OrderBy(p => p.Position)
            .SelectMany(part => part is RestPart rest ? [new RestPart(rest.RestSeconds)] : Done(part, [.. done.Where(d => d.Step.Part == part)], scores))
            .ToList();
        // A rest stands between two parts kept, as a rest line does between two lines (#747).
        parts = [.. parts.Where((part, i) => part is not RestPart || (i > 0 && parts[i - 1] is not RestPart && parts.Skip(i + 1).Any(p => p is not RestPart)))];
        if (parts.Count is 0 or > SessionInput.MaxParts)
        {
            return false;
        }

        session.Replace(new SessionInput.Valid(on, at, session.Notes, parts), now, held);
        return true;
    }

    private static IEnumerable<SessionPart> Done(SessionPart part, List<(RunStep Step, RunResult Result)> done, IReadOnlyDictionary<int, SessionPart> scores)
    {
        if (done.Count == 0)
        {
            yield break;
        }

        // ADR 0049: a WOD stays as it was planned, with its score.
        if (IsWod(part))
        {
            yield return Scored(part, scores[part.Position]);
            yield break;
        }

        if (part is StrengthPart strength)
        {
            foreach (var sets in done.Chunk(StrengthPart.MaxSets))
            {
                var warmups = sets.Select((s, i) => (s.Step.Force!.IsWarmup, i)).Where(s => s.IsWarmup).Select(s => s.i).ToHashSet();
                var failed = sets.Select((s, i) => (s.Result.Failed, i)).Where(s => s.Failed).Select(s => s.i).ToHashSet();
                var reserves = sets.Select((s, i) => (s.Result.RepsInReserve, i)).Where(s => s.RepsInReserve is not null).ToDictionary(s => s.i, s => s.RepsInReserve!.Value);
                // The % of 1RM prescribed stays with its set (#745); the load is the one lifted.
                var percents = sets.Select((s, i) => (s.Step.Force?.PrescribedPercent, i)).Where(s => s.PrescribedPercent is not null).ToDictionary(s => s.i, s => (int)s.PrescribedPercent!.Value);
                var force = new StrengthPart(
                    sets.Select(s => (s.Step.MovementId!.Value, Math.Clamp(s.Result.Reps ?? s.Step.Reps!.Value, 1, StrengthSet.MaxReps), Math.Clamp(s.Result.LoadKg ?? 0, 0, Kilograms.Max))),
                    strength.CapSeconds ?? 0, strength.Note, warmups, failed, strength.FirstPrSearch, reserves, percents);
                yield return Mark(force, part);
            }

            yield break;
        }

        if (part is not AccessoryPart)
        {
            yield return new FreeFormPart(part.Description!);
            yield break;
        }

        if (IsSuperset(part) && Superset(part, done) is { } superset)
        {
            yield return superset;
            yield break;
        }

        var (lines, endsWithRest) = DoneLines(part.Lines(), done);
        if (endsWithRest)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        // Rounds done become sets: a rest said once for each round is said for each set (#791).
        var most = lines.Where(line => line.Sets[0].RestSeconds is null).Select(line => line.Sets.Count).DefaultIfEmpty(0).Max();
        lines = [.. lines.Select(line => line.Sets is [{ RestSeconds: not null } rest] && most > 1 ? (line.MovementId, [.. Enumerable.Repeat(rest, most)]) : line)];

        var renfo = new AccessoryPart(part.Description);
        renfo.ListMovements(lines.Take(PartMovement.MaxPerPart));
        yield return Mark(renfo, part);
    }

    /// <summary>A Renfo done round by round: several rounds, at least one of them of several movements (#824).</summary>
    private static bool IsSuperset(SessionPart part) =>
        Rounds(part) > 1 && part.Blocks().Any(block => block.Lines.Count(line => !IsRest(line)) > 1);

    /// <summary>
    /// A superset as it was done (#824): its rounds in order, those alike that follow one another in one block. Null when it
    /// takes more lines than a part has: it is then told by sets, so that nothing done is left out.
    /// </summary>
    private static AccessoryPart? Superset(SessionPart plan, List<(RunStep Step, RunResult Result)> done)
    {
        var blocks = new List<(int Rounds, List<DoneLine> Lines)>();
        var round = 0;
        var endsWithRest = false;
        foreach (var block in plan.Blocks())
        {
            for (var inBlock = 0; inBlock < block.Rounds; inBlock++)
            {
                round++;
                var (lines, rested) = DoneLines(block.Lines, [.. done.Where(d => d.Step.Round == round)]);
                if (lines.Count == 0)
                {
                    continue;
                }

                endsWithRest = rested;

                if (blocks.Count > 0 && blocks[^1].Rounds < SessionPart.MaxBlockRounds && Alike(blocks[^1].Lines, lines))
                {
                    blocks[^1] = (blocks[^1].Rounds + 1, lines);
                }
                else
                {
                    blocks.Add((1, lines));
                }
            }
        }

        // Nothing follows the last round: the rest that closes it was not taken.
        if (endsWithRest && blocks[^1].Rounds == 1)
        {
            blocks[^1].Lines.RemoveAt(blocks[^1].Lines.Count - 1);
        }

        if (blocks.Sum(block => block.Lines.Count) > PartMovement.MaxPerPart)
        {
            return null;
        }

        var renfo = new AccessoryPart(plan.Description);
        // One block is a Renfo with its number of times, as the form saves it (#746).
        var alone = blocks is [{ Rounds: <= SessionPart.MaxTimes }];
        renfo.ListMovements(
            blocks.SelectMany(block => block.Lines).Select(line => (line.MovementId, line.Sets)),
            blockRounds: alone ? null : [.. blocks.Select(block => (short)block.Rounds)],
            blocks: alone ? null : [.. blocks.SelectMany((block, b) => block.Lines.Select(_ => b))]);
        Mark(renfo, plan);
        if (alone)
        {
            renfo.Repeat(blocks[0].Rounds);
        }

        return renfo;
    }

    private static bool Alike(List<DoneLine> one, List<DoneLine> other) =>
        one.Count == other.Count && one.Zip(other).All(lines => lines.First.MovementId == lines.Second.MovementId
            && lines.First.Sets.Count == lines.Second.Sets.Count
            && lines.First.Sets.Zip(lines.Second.Sets).All(sets => sets.First.Reps == sets.Second.Reps && sets.First.Warmup == sets.Second.Warmup
                && sets.First.RestSeconds == sets.Second.RestSeconds && sets.First.Quantities.SequenceEqual(sets.Second.Quantities)));

    /// <summary>The lines with what was done of each, those with nothing done left out; a rest stands after a line kept.</summary>
    private static (List<DoneLine> Lines, bool EndsWithRest) DoneLines(IReadOnlyList<IReadOnlyList<PartMovement>> planned, List<(RunStep Step, RunResult Result)> done)
    {
        var lines = new List<DoneLine>();
        var endsWithRest = false;
        foreach (var line in planned)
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

            var sets = done.Where(d => line.Contains(d.Step.Line!)).Select(d => (Id: d.Result.Variant?.MovementId ?? line[0].MovementId, Set: Set(d.Step.Line!, d.Result))).ToList();
            // A variant is a line of its own, between those of the planned movement (#305).
            var runs = new List<(Guid Id, List<DoneSet> Sets)>();
            foreach (var (id, set) in sets)
            {
                if (runs.Count > 0 && runs[^1].Id == id)
                {
                    runs[^1].Sets.Add(set);
                }
                else
                {
                    runs.Add((id, [set]));
                }
            }

            lines.AddRange(runs.SelectMany(r => r.Sets.Chunk(PartMovement.MaxSets).Select(chunk => (r.Id, (IReadOnlyList<DoneSet>)chunk))));
            endsWithRest &= sets.Count == 0;
        }

        return (lines, endsWithRest);
    }

    /// <summary>A new part holding a planned WOD as it was, its type, prescription, lines and marks, with its score.</summary>
    private static SessionPart Scored(SessionPart plan, SessionPart score)
    {
        SessionPart done = plan switch
        {
            AmrapPart amrap => new AmrapPart(amrap.Description, amrap.DurationSeconds, null, null),
            ForTimePart forTime => ForTimePart.Unscored(forTime.Description, forTime.TimeCapSeconds),
            EmomPart emom => new EmomPart(emom.Description, emom.IntervalSeconds, emom.IntervalCount, null),
            _ => throw new ArgumentException($"A {plan.GetType().Name} is not a WOD.", nameof(plan)),
        };
        done.ListMovements(plan.Lines().Select(line => (line[0].MovementId,
            (IReadOnlyList<(int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?)>)[.. line.Select(set => ((int?)set.Reps,
                (IReadOnlyList<(QuantityUnit, decimal, bool)>)[.. set.OrderedQuantities().Select(q => (q.Unit, q.Value, q.Pair))], set.IsWarmup, (int?)set.RestSeconds))])),
            plan.Lines().Count(line => line[0].IsBuyIn),
            [.. plan.Lines().Select(line => (int?)line[0].IntervalSeconds)],
            plan.BlockRounds,
            [.. plan.Lines().Select(line => (int)line[0].Block)]);
        done.Repeat(plan.Times);
        done.KeepMarks(plan);
        done.TakeScore(score);
        return done;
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
        if (result.Variant is { } variant)
        {
            int? scaled = planned.Reps is null ? null : Math.Clamp(result.Reps ?? planned.Reps.Value, 1, PartMovement.MaxReps);
            return (scaled, variant.BoxCm is { } cm ? [(QuantityUnit.Cm, cm, false)] : [], planned.IsWarmup, null);
        }

        var quantities = planned.OrderedQuantities().Where(q => q.Unit != QuantityUnit.Kg).Select(q => (q.Unit, q.Value, q.Pair)).ToList();
        if (result.LoadKg is { } load && load > 0)
        {
            var pair = planned.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg)?.Pair ?? RenfoPlanner.IsHeldInEachHand(planned.Movement?.Name);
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
        // #747: a rest between two parts is the page's (Paced), and is not something to say done.
        if (part is RestPart)
        {
            return [];
        }

        // ADR 0049: a WOD is done in one go with the box's clock, planned for its duration, cap or intervals.
        if (IsWod(part))
        {
            var planned = part switch
            {
                AmrapPart amrap => amrap.DurationSeconds,
                ForTimePart forTime => forTime.TimeCapSeconds ?? 0,
                _ => ((EmomPart)part).TotalSeconds,
            };
            return [new RunStep(part, RunStepKind.Wod, 1, planned * part.Times)];
        }

        if (part is StrengthPart strength)
        {
            var sets = strength.Sets.OrderBy(s => s.Position).ToList();
            // A Force part stores a cap and no rest: its sets share the cap. The rests of a proposed one are the page's (Paced).
            var each = sets.Count > 0 && strength.CapSeconds is { } cap ? cap / sets.Count : RenfoPlanner.SetSeconds;
            return Enumerable.Range(1, part.Times).SelectMany(round =>
                sets.Select(s => new RunStep(part, RunStepKind.Set, round, each, s.MovementId, s.Lift?.Name, s.Reps, s.LoadKg, true, Force: s)));
        }

        var lines = part.Lines();
        if (lines.Count == 0)
        {
            return [new RunStep(part, RunStepKind.Free, 1, 0)];
        }

        // The rounds of every block follow one another and are counted on through the blocks (#746): "3 rounds of A, then
        // 2 of B" runs as rounds 1 to 5 of 5. A part without blocks is one block of its count.
        var steps = new List<RunStep>();
        var round = 0;
        foreach (var block in part.Blocks())
        {
            for (var inBlock = 0; inBlock < block.Rounds; inBlock++)
            {
                round++;
                for (var l = 0; l < block.Lines.Count; l++)
                {
                    var line = block.Lines[l];
                    // By sets, a rest is taken after each set (#791, #811): "4 × 12, rest 4 × 1:30" is a set, then a rest, four times.
                    if (block.Rounds == 1 && !IsRest(line) && RestsAfter(block.Lines, l) is var (closing, rests))
                    {
                        for (; l < closing; l++)
                        {
                            steps.AddRange(block.Lines[l].SelectMany((set, s) => new[] { Set(part, round, set), Rest(part, round, rests[s]) }));
                        }

                        continue;
                    }

                    // A rest line runs like any line (#561): each of its sets in turn, each round.
                    if (IsRest(line))
                    {
                        steps.AddRange(line.Select(set => Rest(part, round, set)));
                        continue;
                    }

                    steps.AddRange(line.Select(set => Set(part, round, set)));
                }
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

    /// <summary>
    /// The rest line taken after each set of the movements from <paramref name="first"/> to it, with its index; null when
    /// there is none, or when it is one that runs in its turn. It has as many rests as the movement with the most sets, of
    /// those above it or of the part: the ones a movement with fewer sets leaves are not taken.
    /// </summary>
    private static (int Index, IReadOnlyList<PartMovement> Rests)? RestsAfter(IReadOnlyList<IReadOnlyList<PartMovement>> lines, int first)
    {
        var index = Enumerable.Range(first, lines.Count - first).FirstOrDefault(i => IsRest(lines[i]), -1);
        if (index < 0 || lines[index].Count == 1)
        {
            return null;
        }

        var count = lines[index].Count;
        return count == lines.Skip(first).Take(index - first).Max(line => line.Count) || count == lines.Where(line => !IsRest(line)).Max(line => line.Count)
            ? (index, lines[index])
            : null;
    }

    private static RunStep Rest(SessionPart part, int round, PartMovement set) =>
        new(part, RunStepKind.Rest, round, set.RestSeconds ?? 0, Seconds: set.RestSeconds);

    private static RunStep Set(SessionPart part, int round, PartMovement set)
    {
        var quantities = set.OrderedQuantities().ToList();
        var seconds = quantities.Where(q => q.Unit is QuantityUnit.Second or QuantityUnit.Minute)
            .Select(q => (int?)(int)(q.Value * (q.Unit == QuantityUnit.Minute ? 60 : 1))).FirstOrDefault();
        int? most = null;
        var loadedHold = false;
        // A carry or a loaded hold of a Renfo has its load on its line, which takes one quantity: it is timed all the same.
        if (seconds is null && set.Reps is null && RenfoPlanner.LoadedHolds.Contains(set.Movement?.Name) && part is AccessoryPart
            && quantities.All(q => q.Unit == QuantityUnit.Kg))
        {
            // Planned for 30 s, held for up to 45: the run records how long, to judge the load (#358).
            seconds = RenfoPlanner.HoldSeconds;
            most = RenfoPlanner.MaxHoldSeconds;
            loadedHold = true;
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
            // A hold planned without its load is given one in the run (#714).
            load is not null || loadedHold || set.Movement?.IsLift == true,
            seconds,
            [.. quantities.Where(q => q.Unit is not (QuantityUnit.Kg or QuantityUnit.Second or QuantityUnit.Minute)).Select(q => (q.Unit, q.Value))],
            set,
            Pair: load?.Pair ?? (loadedHold && RenfoPlanner.IsHeldInEachHand(set.Movement?.Name)),
            MaxSeconds: most);
    }
}
