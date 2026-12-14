namespace Chalker.Domain;

/// <summary>
/// What a movement of a proposed Renfo is proposed with (ADR 0035): the sets, the reps, the share of the 1RM and the
/// rest. A held movement takes <see cref="RenfoPlanner.HoldSeconds"/> in place of the reps.
/// </summary>
/// <param name="Sets">How many times the part is done.</param>
/// <param name="Reps">The reps prefilled.</param>
/// <param name="MinReps">The bottom of the target.</param>
/// <param name="MaxReps">The top of the target.</param>
/// <param name="LoadShare">The load prefilled, as a share of the 1RM.</param>
/// <param name="RestSeconds">The rest after each time.</param>
/// <param name="SetSeconds">The time of one set, to estimate the session.</param>
/// <param name="Superset">Whether two movements of this prescription can make a superset.</param>
public sealed record Prescription(int Sets, int Reps, int MinReps, int MaxReps, decimal LoadShare, int RestSeconds, int SetSeconds, bool Superset)
{
    /// <summary>4 times 12 reps, target 12 to 15, at the middle of 60 to 70 % of the 1RM, 1 min 30 of rest.</summary>
    public static readonly Prescription Base = new(4, 12, 12, 15, 0.65m, 90, RenfoPlanner.SetSeconds, Superset: true);

    /// <summary>5 times 3 reps at 65 % of the 1RM, 2 min of rest, never in a superset: the bar stays fast.</summary>
    public static readonly Prescription Power = new(5, 3, 3, 3, 0.65m, 120, 30, Superset: false);
}

/// <summary>A part of a proposed Renfo: a superset of two movements or a movement alone, and their prescription.</summary>
/// <param name="Movements">The names of its one or two movements.</param>
public sealed record RenfoPart(IReadOnlyList<string> Movements, Prescription Prescription);

/// <summary>A proposed Renfo (#204): its parts and how long it lasts.</summary>
/// <param name="Blocks">The parts in order.</param>
/// <param name="Seconds">The estimated length of the parts, the warm-up not included.</param>
public sealed record RenfoProposal(IReadOnlyList<RenfoPart> Blocks, int Seconds)
{
    public IEnumerable<string> Movements => Blocks.SelectMany(b => b.Movements);
}

/// <summary>How the load of a dumbbell or kettlebell movement is derived from a barbell lift.</summary>
/// <param name="Lift">The lift whose 1RM is the reference.</param>
/// <param name="Share">The estimated 1RM of the movement, for one bell, as a share of the lift's.</param>
/// <param name="Pair">Done with a bell in each hand.</param>
public sealed record BellReference(string Lift, decimal Share, bool Pair = false);

/// <summary>
/// Proposes a Renfo session for chosen skills from the movements that build towards them (ADR 0026, ADR 0029). Pure:
/// loads, dates and French text belong to the page.
/// </summary>
public static class RenfoPlanner
{
    public const int MaxSkillsets = 2;
    public const int MaxSkillsPerSkillset = 2;
    public const int MaxMovements = 6;

    /// <summary>The working parts, supersets or movements alone, of a proposal (#321).</summary>
    public const int MaxBlocks = 3;

    /// <summary>The parts of a proposal a muscle is principal in (#321).</summary>
    public const int MaxBlocksPerMuscle = 2;

    /// <summary>The session lasts at most an hour, warm-up included.</summary>
    public const int MaxSeconds = 3600;

    public const int WarmupSeconds = 600;

    /// <summary>The seconds prefilled on a held movement; the target is from them up to <see cref="MaxHoldSeconds"/>.</summary>
    public const int HoldSeconds = 30;

    public const int MaxHoldSeconds = 45;

    /// <summary>A barbell takes the same plate on each side, the smallest step being 2.5 kg a side.</summary>
    private const decimal BarbellStepKg = 5m;

    /// <summary>
    /// By dumbbell or kettlebell movement, the lift its load comes from (docs/reference/renfo-loads.md). The shares are
    /// estimates, and a kettlebell takes that of the dumbbell. A movement not listed gets no load.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, BellReference> BellReferences = new Dictionary<string, BellReference>
    {
        ["Bicep curl"] = new("Strict press", 0.33m, Pair: true),
        ["DB Bench press"] = new("Bench press", 0.40m, Pair: true),
        ["DB Bulgarian split squat"] = new("Back squat", 0.25m, Pair: true),
        ["DB Cyclist goblet squat"] = new("Front squat", 0.40m),
        ["DB Goblet squat"] = new("Front squat", 0.40m),
        ["DB Pullover"] = new("Bench press", 0.30m),
        ["DB Row"] = new("Bench press", 0.45m),
        ["DB Single-leg Romanian deadlift"] = new("Romanian deadlift", 0.30m),
        ["DB Step-down"] = new("Back squat", 0.20m),
        ["DB Strict press"] = new("Strict press", 0.45m, Pair: true),
        ["Farmer carry"] = new("Deadlift", 0.45m, Pair: true),
        ["KB Goblet squat"] = new("Front squat", 0.40m),
        ["KB Row"] = new("Bench press", 0.45m),
        ["KB Strict press"] = new("Strict press", 0.45m, Pair: true),
        ["Wrist curl"] = new("Deadlift", 0.10m),
    };

    /// <summary>
    /// By barbell movement that is not a lift, the lift its load comes from and the share of that lift's 1RM it is
    /// estimated to have (docs/reference/renfo-loads.md). Held movements are absent: they are proposed with a time only.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Lift, decimal Share)> BarbellReferences = new Dictionary<string, (string, decimal)>
    {
        ["Barbell row"] = ("Bench press", 0.85m),
        ["Front rack lunge"] = ("Front squat", 0.65m),
        ["Incline bench press"] = ("Bench press", 0.75m),
        ["Overhead shrug"] = ("Strict press", 0.90m),
        ["Pendlay row"] = ("Bench press", 0.85m),
    };

    /// <summary>An empty barbell: nothing lighter is proposed.</summary>
    private const decimal EmptyBarKg = 20m;

    /// <summary>How far under the lightest bell a target may be and still start with it.</summary>
    private const decimal LightestMarginKg = 2m;

    /// <summary>The time of one set of base or of a run, to estimate the session, and the rest between two parts in which the next is set up (#320).</summary>
    internal const int SetSeconds = 45;

    internal const short SetupSeconds = 120;

    /// <summary>Held for time though its load is in kg: its line takes the load, and its part says the time.</summary>
    internal const string Carry = "Farmer carry";

    public static bool IsHeld(SeedMovement movement) => movement.Unit == QuantityUnit.Second || movement.Name == Carry;

    /// <summary>The prescription a movement is proposed with (ADR 0035): power for a movement marked so, else base.</summary>
    public static Prescription PrescriptionOf(SeedMovement movement) => movement.Power ? Prescription.Power : Prescription.Base;

    /// <summary>The barbell load to start with for a lift of this 1RM, to the nearest 5 kg.</summary>
    public static decimal Load(decimal oneRepMaxKg, Prescription prescription) =>
        Math.Round(oneRepMaxKg * prescription.LoadShare / BarbellStepKg, MidpointRounding.AwayFromZero) * BarbellStepKg;

    /// <summary>The barbell load of a movement that is not a lift, from the 1RM of its reference lift.</summary>
    public static decimal BarbellLoad(decimal liftMaxKg, decimal share, Prescription prescription) =>
        Math.Max(EmptyBarKg, Load(liftMaxKg * share, prescription));

    /// <summary>
    /// The dumbbell or kettlebell to start with, from the 1RM of the reference lift: the closest of the standard
    /// ones, the lighter of two as close. Null when the target is more than 2 kg under the lightest.
    /// </summary>
    public static decimal? BellLoad(decimal liftMaxKg, BellReference reference, StandardKind kind, Prescription prescription)
    {
        var target = liftMaxKg * reference.Share * prescription.LoadShare;
        var bells = Standards.Values(kind);
        return target < bells.Min() - LightestMarginKg ? null : bells.MinBy(kg => (Math.Abs(kg - target), kg));
    }

    /// <summary>
    /// The skills of a skillset one can plan for (#297): the started ones first, then the available ones, then the
    /// achieved ones, each in tree order. Locked skills are left out, and those marked as having no Renfo (#353).
    /// </summary>
    public static IReadOnlyList<Skill> Offered(Skillset skillset, SkillProgress progress) =>
        [.. skillset.Skills.Where(s => !s.NoRenfo && progress.StateOf(s) != SkillState.Locked).OrderBy(s => progress.StateOf(s) switch
        {
            SkillState.Available => 1,
            SkillState.Achieved => 2,
            _ => 0,
        })];

    /// <summary>
    /// The skills of these keys, in tree order: 1 or 2 skillsets and 1 or 2 skills in each, none locked or marked as
    /// having no Renfo (#353). Null when the choice breaks one of these rules.
    /// </summary>
    public static IReadOnlyList<Skill>? Choose(IReadOnlyList<string> keys, SkillCatalogue catalogue, SkillProgress progress)
    {
        var chosen = catalogue.All.Where(s => keys.Contains(s.Key)).ToList();
        var skillsets = chosen.GroupBy(s => s.Skillset).ToList();
        return chosen.Count > 0 && chosen.Count == keys.Distinct().Count()
            && skillsets.Count <= MaxSkillsets && skillsets.All(f => f.Count() <= MaxSkillsPerSkillset)
            && !chosen.Any(s => s.NoRenfo || progress.StateOf(s) == SkillState.Locked)
                ? chosen
                : null;
    }

    /// <summary>
    /// By movement name key, the skillset it works towards among these skills (#298); the first in tree order for a
    /// movement that works towards two.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Skillsets(IReadOnlyList<string> skillKeys, SkillCatalogue catalogue) =>
        catalogue.All.Where(s => skillKeys.Contains(s.Key))
            .SelectMany(s => s.SupportedBy.Select(x => (Movement: Movement.KeyOf(x.Movement), s.Skillset)))
            .DistinctBy(x => x.Movement)
            .ToDictionary(x => x.Movement, x => x.Skillset);

    /// <summary>
    /// The movements a random draw chooses from to replace <paramref name="current"/> (#252): first the other variants
    /// of its family (ADR 0035); then those the chosen skills depend on; when none is left, those any skill depends on
    /// that share a principal muscle with it. Never one of the session, nor after the variants one whose family is in
    /// the session, and not one already drawn away until all have been: <c>Restarted</c> then says so. In a superset
    /// (<paramref name="superset"/>), only movements of the prescription of the replaced one: its part keeps its sets
    /// and its rest.
    /// </summary>
    public static (IReadOnlyList<string> Names, bool Restarted) Alternatives(
        string current, IReadOnlyList<Skill> chosen, SkillCatalogue skills, MovementCatalogue movements,
        IEnumerable<string> inSession, IEnumerable<string> drawn, bool superset = false)
    {
        var taken = inSession.Append(current).Select(Movement.KeyOf).ToHashSet();
        var seen = drawn.Select(Movement.KeyOf).ToHashSet();
        var replaced = movements.Find(Movement.KeyOf(current));
        var muscles = replaced?.Muscles.Principal ?? [];
        var gestures = taken.Select(movements.Find).OfType<SeedMovement>().Select(m => m.Gesture).ToHashSet();
        bool Fits(SeedMovement m) => !superset || replaced is null || PrescriptionOf(m) == PrescriptionOf(replaced);
        List<string> Free(IEnumerable<Skill> from) =>
            [.. from.SelectMany(s => s.SupportedBy).Select(x => movements.Find(Movement.KeyOf(x.Movement))!)
                .Where(m => !gestures.Contains(m.Gesture) && Fits(m)).Select(m => m.Name).Distinct()];

        List<string> variants = replaced?.VariantOf is { } family
            ? [.. movements.All.Where(m => m.VariantOf == family && !taken.Contains(Movement.KeyOf(m.Name)) && Fits(m)).Select(m => m.Name)]
            : [];
        var own = Free(chosen);
        var similar = Free(skills.All).Where(n => movements.Find(Movement.KeyOf(n))!.Muscles.Principal.Intersect(muscles).Any()).ToList();
        foreach (var tier in new[] { variants, own, similar })
        {
            var fresh = tier.Where(n => !seen.Contains(Movement.KeyOf(n))).ToList();
            if (fresh.Count > 0)
            {
                return (fresh, false);
            }
        }

        return (variants.Count > 0 ? variants : own.Count > 0 ? own : similar, true);
    }

    /// <summary>
    /// At most <see cref="MaxMovements"/> movements in at most <see cref="MaxBlocks"/> parts, at least one per skill, a
    /// shared one once, and one of a family of variants (<see cref="OneVariant"/>): each skill first takes its most useful movement that keeps the limits unless it already has one,
    /// then the skills take their next ones in turn, those that would break a limit left out. A skill none of whose
    /// movements keeps them still takes its first one. Movements that no skill depends on are dropped, the last first,
    /// until the session fits in <see cref="MaxSeconds"/>, the athlete's rest between parts counted before each (#332)
    /// and each part with the sets and the rest of its prescription.
    /// </summary>
    public static RenfoProposal For(IReadOnlyList<Skill> skills, MovementCatalogue movements, int warmupSeconds = WarmupSeconds, int setupSeconds = SetupSeconds)
    {
        var supports = OneVariant(skills, movements);
        var chosen = new List<string>();

        bool Keeps(string candidate)
        {
            var (now, then) = (Arrange(chosen, movements), Arrange([.. chosen, candidate], movements));
            return then.Extra == 0 && then.Forced <= now.Forced && then.Excess <= now.Excess;
        }

        foreach (var own in supports)
        {
            if (own.Count > 0 && !own.Any(chosen.Contains))
            {
                chosen.Add(own.FirstOrDefault(Keeps) ?? own[0]);
            }
        }

        for (var added = true; added && chosen.Count < MaxMovements;)
        {
            added = false;
            foreach (var own in supports)
            {
                if (chosen.Count < MaxMovements && own.FirstOrDefault(m => !chosen.Contains(m) && Keeps(m)) is { } next)
                {
                    chosen.Add(next);
                    added = true;
                }
            }
        }

        while (true)
        {
            var blocks = Arrange(chosen, movements).Blocks;
            var seconds = blocks.Sum(b => setupSeconds + (b.Prescription.Sets * ((b.Movements.Count * b.Prescription.SetSeconds) + b.Prescription.RestSeconds)));
            var spare = chosen.LastOrDefault(m => supports.All(own => !own.Contains(m) || own.Count(chosen.Contains) > 1));
            if (seconds + warmupSeconds <= MaxSeconds || spare is null)
            {
                return new RenfoProposal(blocks, seconds);
            }

            chosen.Remove(spare);
        }
    }

    /// <summary>
    /// The list of each skill with one movement a family of variants (ADR 0035), at the place of the first of them: its
    /// first variant, or the one a skill before it kept, which it then counts as its own.
    /// </summary>
    private static List<List<string>> OneVariant(IReadOnlyList<Skill> skills, MovementCatalogue movements)
    {
        var kept = new Dictionary<string, string>();
        var lists = new List<List<string>>();
        foreach (var skill in skills)
        {
            var own = new List<string>();
            foreach (var movement in skill.SupportedBy.Select(x => movements.Find(Movement.KeyOf(x.Movement))!).DistinctBy(m => m.Gesture))
            {
                kept.TryAdd(movement.Gesture, movement.Name);
                own.Add(kept[movement.Gesture]);
            }

            lists.Add(own);
        }

        return lists;
    }

    /// <summary>
    /// The sets of each targeted warm-up movement: after a general movement of 4 minutes, about a minute a set fills
    /// the 6 minutes left.
    /// </summary>
    public static int WarmupSets(int targeted) => targeted == 0 ? 0 : Math.Max(1, (int)Math.Round(6m / targeted, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The movements as parts of one or two, with what they break: parts beyond <see cref="MaxBlocks"/>, supersets
    /// whose two movements share a principal muscle, and parts beyond <see cref="MaxBlocksPerMuscle"/> for a muscle.
    /// </summary>
    private sealed record Arrangement(List<RenfoPart> Blocks, int Extra, int Forced, int Excess);

    /// <summary>
    /// The best arrangement of the movements: no more parts than allowed; then as few supersets sharing a principal
    /// muscle as can be; then muscles in as few parts beyond their limit; then as many supersets as possible, sharing
    /// as few other muscles as possible. A superset holds two movements of one prescription, never a power movement
    /// (ADR 0035). The power parts come first, and in each prescription the movements left alone come last.
    /// </summary>
    private static Arrangement Arrange(IReadOnlyList<string> names, MovementCatalogue movements)
    {
        MuscleLevels Muscles(string name) => movements.Find(Movement.KeyOf(name))!.Muscles;
        Prescription Of(string name) => PrescriptionOf(movements.Find(Movement.KeyOf(name))!);

        IEnumerable<List<IReadOnlyList<string>>> Splits(IReadOnlyList<string> left)
        {
            if (left.Count == 0)
            {
                yield return [];
                yield break;
            }

            foreach (var other in left.Skip(1).Where(n => Of(left[0]).Superset && Of(n) == Of(left[0])))
            {
                foreach (var rest in Splits([.. left.Skip(1).Where(n => n != other)]))
                {
                    yield return [[left[0], other], .. rest];
                }
            }

            foreach (var rest in Splits([.. left.Skip(1)]))
            {
                yield return [[left[0]], .. rest];
            }
        }

        var best = Splits(names).Select(blocks =>
        {
            var pairs = blocks.Where(b => b.Count > 1).ToList();
            var forced = pairs.Count(b => Muscles(b[0]).Principal.Intersect(Muscles(b[1]).Principal).Any());
            var overlap = pairs.Sum(b => Muscles(b[0]).Principal.Concat(Muscles(b[0]).Secondary)
                .Intersect(Muscles(b[1]).Principal.Concat(Muscles(b[1]).Secondary)).Count());
            var excess = blocks.SelectMany(b => b.SelectMany(n => Muscles(n).Principal).Distinct())
                .CountBy(muscle => muscle)
                .Sum(m => Math.Max(0, m.Value - MaxBlocksPerMuscle));
            var score = (Math.Max(0, blocks.Count - MaxBlocks), forced, excess, -pairs.Count, overlap);
            return (Blocks: blocks, Score: score);
        }).MinBy(a => a.Score);

        var parts = best.Blocks.Select(b => new RenfoPart(b, Of(b[0])))
            .OrderBy(b => b.Prescription == Prescription.Power ? 0 : 1).ThenByDescending(b => b.Movements.Count);
        return new Arrangement([.. parts], best.Score.Item1, best.Score.forced, best.Score.excess);
    }
}
