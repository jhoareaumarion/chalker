namespace Chalker.Domain;

/// <summary>A proposed Renfo (#204): its parts, each a superset of two movements or a movement alone, and how long it lasts.</summary>
/// <param name="Blocks">The parts in order, each as the names of its one or two movements.</param>
/// <param name="Seconds">The estimated length of the parts, the warm-up not included.</param>
public sealed record RenfoProposal(IReadOnlyList<IReadOnlyList<string>> Blocks, int Seconds)
{
    public IEnumerable<string> Movements => Blocks.SelectMany(b => b);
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
    public const int MaxFamilies = 2;
    public const int MaxSkillsPerFamily = 2;
    public const int MaxMovements = 6;

    /// <summary>The session lasts at most an hour, warm-up included.</summary>
    public const int MaxSeconds = 3600;

    public const int WarmupSeconds = 600;

    /// <summary>How many times a part is done, and the rest after each time.</summary>
    public const int Rounds = 4;

    public const int RestSeconds = 90;

    /// <summary>The reps prefilled; the target is from them up to <see cref="MaxReps"/>.</summary>
    public const int Reps = 12;

    public const int MaxReps = 15;

    /// <summary>The seconds prefilled on a held movement; the target is from them up to <see cref="MaxHoldSeconds"/>.</summary>
    public const int HoldSeconds = 30;

    public const int MaxHoldSeconds = 45;

    /// <summary>The load prefilled, as a share of the 1RM (the middle of 60 to 70 %).</summary>
    public const decimal LoadShare = 0.65m;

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
        ["DB Goblet squat"] = new("Front squat", 0.40m),
        ["DB Pullover"] = new("Bench press", 0.30m),
        ["DB Row"] = new("Bench press", 0.45m),
        ["DB Single-leg Romanian deadlift"] = new("Romanian deadlift", 0.30m),
        ["DB Step-down"] = new("Back squat", 0.20m),
        ["DB Strict press"] = new("Strict press", 0.45m, Pair: true),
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
    };

    /// <summary>An empty barbell: nothing lighter is proposed.</summary>
    private const decimal EmptyBarKg = 20m;

    /// <summary>How far under the lightest bell a target may be and still start with it.</summary>
    private const decimal LightestMarginKg = 2m;

    /// <summary>The time of one set, to estimate the session, and the rest between two parts in which the next is set up (#320).</summary>
    internal const int SetSeconds = 45;

    internal const int SetupSeconds = 120;

    /// <summary>Held for time though its load is in kg.</summary>
    private const string Carry = "Farmer carry";

    public static bool IsHeld(SeedMovement movement) => movement.Unit == QuantityUnit.Second || movement.Name == Carry;

    /// <summary>The barbell load to start with for a lift of this 1RM, to the nearest 5 kg.</summary>
    public static decimal Load(decimal oneRepMaxKg) => Math.Round(oneRepMaxKg * LoadShare / BarbellStepKg, MidpointRounding.AwayFromZero) * BarbellStepKg;

    /// <summary>The barbell load of a movement that is not a lift, from the 1RM of its reference lift.</summary>
    public static decimal BarbellLoad(decimal liftMaxKg, decimal share) => Math.Max(EmptyBarKg, Load(liftMaxKg * share));

    /// <summary>
    /// The dumbbell or kettlebell to start with, from the 1RM of the reference lift: the closest of the standard
    /// ones, the lighter of two as close. Null when the target is more than 2 kg under the lightest.
    /// </summary>
    public static decimal? BellLoad(decimal liftMaxKg, BellReference reference, StandardKind kind)
    {
        var target = liftMaxKg * reference.Share * LoadShare;
        var bells = Standards.Values(kind);
        return target < bells.Min() - LightestMarginKg ? null : bells.MinBy(kg => (Math.Abs(kg - target), kg));
    }

    /// <summary>
    /// The skills of a family one can plan for (#297): the started ones first, then the available ones, then the
    /// achieved ones, each in tree order. Locked skills are left out.
    /// </summary>
    public static IReadOnlyList<Skill> Offered(SkillFamily family, SkillProgress progress) =>
        [.. family.Skills.Where(s => progress.StateOf(s) != SkillState.Locked).OrderBy(s => progress.StateOf(s) switch
        {
            SkillState.Available => 1,
            SkillState.Achieved => 2,
            _ => 0,
        })];

    /// <summary>
    /// The skills of these keys, in tree order: 1 or 2 families and 1 or 2 skills in each, none locked. Null when
    /// the choice breaks one of these rules.
    /// </summary>
    public static IReadOnlyList<Skill>? Choose(IReadOnlyList<string> keys, SkillCatalogue catalogue, SkillProgress progress)
    {
        var chosen = catalogue.All.Where(s => keys.Contains(s.Key)).ToList();
        var families = chosen.GroupBy(s => s.Family).ToList();
        return chosen.Count > 0 && chosen.Count == keys.Distinct().Count()
            && families.Count <= MaxFamilies && families.All(f => f.Count() <= MaxSkillsPerFamily)
            && !chosen.Any(s => progress.StateOf(s) == SkillState.Locked)
                ? chosen
                : null;
    }

    /// <summary>
    /// By movement name key, the family it works towards among these skills (#298); the first in tree order for a
    /// movement that works towards two.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Families(IReadOnlyList<string> skillKeys, SkillCatalogue catalogue) =>
        catalogue.All.Where(s => skillKeys.Contains(s.Key))
            .SelectMany(s => s.SupportedBy.Select(x => (Movement: Movement.KeyOf(x.Movement), s.Family)))
            .DistinctBy(x => x.Movement)
            .ToDictionary(x => x.Movement, x => x.Family);

    /// <summary>
    /// The movements a random draw chooses from to replace <paramref name="current"/> (#252): those the chosen skills
    /// depend on; when none is left, those any skill depends on that share a principal muscle with it. Never one of
    /// the session, and not one already drawn away until all have been: <c>Restarted</c> then says so.
    /// </summary>
    public static (IReadOnlyList<string> Names, bool Restarted) Alternatives(
        string current, IReadOnlyList<Skill> chosen, SkillCatalogue skills, MovementCatalogue movements,
        IEnumerable<string> inSession, IEnumerable<string> drawn)
    {
        var taken = inSession.Append(current).Select(Movement.KeyOf).ToHashSet();
        var seen = drawn.Select(Movement.KeyOf).ToHashSet();
        var muscles = movements.Find(Movement.KeyOf(current))?.Muscles.Principal ?? [];
        List<string> Free(IEnumerable<Skill> from) =>
            [.. from.SelectMany(s => s.SupportedBy).Select(x => movements.Find(Movement.KeyOf(x.Movement))!.Name)
                .Distinct().Where(n => !taken.Contains(Movement.KeyOf(n)))];

        var own = Free(chosen);
        var similar = Free(skills.All).Where(n => movements.Find(Movement.KeyOf(n))!.Muscles.Principal.Intersect(muscles).Any()).ToList();
        foreach (var tier in new[] { own, similar })
        {
            var fresh = tier.Where(n => !seen.Contains(Movement.KeyOf(n))).ToList();
            if (fresh.Count > 0)
            {
                return (fresh, false);
            }
        }

        return (own.Count > 0 ? own : similar, true);
    }

    /// <summary>
    /// At most <see cref="MaxMovements"/> movements, at least one per skill, a shared one once: each skill first takes
    /// its most useful movement unless it already has one, then the skills take their next ones in turn. Movements
    /// that no skill depends on are dropped, the last first, until the session fits in <see cref="MaxSeconds"/>.
    /// </summary>
    public static RenfoProposal For(IReadOnlyList<Skill> skills, MovementCatalogue movements, int warmupSeconds = WarmupSeconds)
    {
        var supports = skills.Select(s => s.SupportedBy.Select(x => movements.Find(Movement.KeyOf(x.Movement))!.Name).ToList()).ToList();
        var chosen = new List<string>();
        foreach (var own in supports)
        {
            if (own.Count > 0 && !own.Any(chosen.Contains))
            {
                chosen.Add(own[0]);
            }
        }

        for (var added = true; added && chosen.Count < MaxMovements;)
        {
            added = false;
            foreach (var own in supports)
            {
                if (chosen.Count < MaxMovements && own.FirstOrDefault(m => !chosen.Contains(m)) is { } next)
                {
                    chosen.Add(next);
                    added = true;
                }
            }
        }

        while (true)
        {
            var blocks = Supersets(chosen, movements);
            var seconds = blocks.Sum(b => SetupSeconds + (Rounds * ((b.Count * SetSeconds) + RestSeconds)));
            var spare = chosen.LastOrDefault(m => supports.All(own => !own.Contains(m) || own.Count(chosen.Contains) > 1));
            if (seconds + warmupSeconds <= MaxSeconds || spare is null)
            {
                return new RenfoProposal(blocks, seconds);
            }

            chosen.Remove(spare);
        }
    }

    /// <summary>
    /// The sets of each targeted warm-up movement: after a general movement of 4 minutes, about a minute a set fills
    /// the 6 minutes left.
    /// </summary>
    public static int WarmupSets(int targeted) => targeted == 0 ? 0 : Math.Max(1, (int)Math.Round(6m / targeted, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The movements in as many supersets as possible of two that share no principal muscle, sharing as few other
    /// muscles as possible; the movements left alone come after.
    /// </summary>
    private static List<IReadOnlyList<string>> Supersets(IReadOnlyList<string> names, MovementCatalogue movements)
    {
        MuscleLevels Muscles(string name) => movements.Find(Movement.KeyOf(name))!.Muscles;

        (int Pairs, int Overlap, List<IReadOnlyList<string>> Blocks) Best(IReadOnlyList<string> left)
        {
            if (left.Count == 0)
            {
                return (0, 0, []);
            }

            var first = left[0];
            (int Pairs, int Overlap, List<IReadOnlyList<string>> Blocks)? best = null;
            void Offer(int pairs, int overlap, List<IReadOnlyList<string>> blocks)
            {
                if (best is not { } b || pairs > b.Pairs || (pairs == b.Pairs && overlap < b.Overlap))
                {
                    best = (pairs, overlap, blocks);
                }
            }

            foreach (var other in left.Skip(1))
            {
                if (Muscles(first).Principal.Intersect(Muscles(other).Principal).Any())
                {
                    continue;
                }

                var rest = Best([.. left.Skip(1).Where(n => n != other)]);
                var shared = Muscles(first).Principal.Concat(Muscles(first).Secondary)
                    .Intersect(Muscles(other).Principal.Concat(Muscles(other).Secondary)).Count();
                Offer(rest.Pairs + 1, rest.Overlap + shared, [[first, other], .. rest.Blocks]);
            }

            var alone = Best([.. left.Skip(1)]);
            Offer(alone.Pairs, alone.Overlap, [[first], .. alone.Blocks]);
            return best!.Value;
        }

        return [.. Best(names).Blocks.OrderByDescending(b => b.Count)];
    }
}
