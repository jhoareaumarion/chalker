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

    /// <summary>5 times 5 reps, target 3 to 6, at 85 % of the 1RM, 2 min 30 of rest.</summary>
    public static readonly Prescription Strength = new(5, 5, 3, 6, 0.85m, 150, 30, Superset: true);

    /// <summary>5 times 3 reps at 65 % of the 1RM, 2 min of rest, never in a superset: the bar stays fast.</summary>
    public static readonly Prescription Power = new(5, 3, 3, 3, 0.65m, 120, 30, Superset: false);

    /// <summary>
    /// The working sets of the lift of a Renfo for its PR, in a Force part and never in a Renfo part (ADR 0046): 4 times
    /// 3 reps, target 3 to 5, at 85 % of the 1RM, 3 min of rest.
    /// </summary>
    public static readonly Prescription Lift = new(4, 3, 3, 5, 0.85m, 180, 30, Superset: false);

    /// <summary>The same for a lift marked <c>drop</c>, the Olympic lifts and the jerks: 5 times 2 reps, target 2 to 4, at 80 %, 2 min of rest.</summary>
    public static readonly Prescription DropLift = new(5, 2, 2, 4, 0.80m, 120, 30, Superset: false);
}

/// <summary>
/// What a chosen skill of a proposed Renfo is worked for (ADR 0035). It sets the prescription of the movements that
/// build towards the skill. Proposed from the athlete's progress, changed by the athlete, never stored.
/// </summary>
public enum RenfoType
{
    Base,
    Strength,

    /// <summary>
    /// The skill itself, or a regression of it, practised first (#361); then up to two loaded movements of the skill,
    /// which work for strength.
    /// </summary>
    Transfer,
}

/// <summary>What a practice of a skill is: it sets its prescription (docs/reference/skill-regressions.md).</summary>
public enum PracticeKind
{
    /// <summary>The skill itself, counted in reps: half of the most reps in a row.</summary>
    Skill,

    /// <summary>The skill itself, counted in seconds or metres: half of the best.</summary>
    Hold,

    /// <summary>A rope skill: half of the best unbroken set, a short rest.</summary>
    Rope,

    /// <summary>A negative: 1 rep, then up to 3, each lowered in 5 seconds.</summary>
    Negative,

    /// <summary>A hold that is a regression: half of the best hold, between 5 and 20 seconds.</summary>
    ShortHold,

    /// <summary>An assisted or easier version, or the skill before: 3 to 6 reps with 3 in reserve.</summary>
    Easier,

    /// <summary>A drill: 5 to 10 reps, a short rest.</summary>
    Drill,
}

/// <summary>
/// The practice a part of a transfer Renfo holds (#361): which skill it works towards, and the instruction of the
/// regression when it is a movement done differently.
/// </summary>
public sealed record Practice(string SkillKey, PracticeKind Kind, string? Instruction = null);

/// <summary>A part of a proposed Renfo: a superset of two movements or a movement alone, and their prescription.</summary>
/// <param name="Movements">The names of its one or two movements.</param>
/// <param name="Practice">Set for the practice of a skill in transfer, always alone in its part.</param>
public sealed record RenfoPart(IReadOnlyList<string> Movements, Prescription Prescription, Practice? Practice = null);

/// <summary>A set of the lift of a Renfo for its PR (ADR 0046): its reps and its load, a warm-up set flagged.</summary>
public sealed record LiftSet(int Reps, decimal LoadKg, bool IsWarmup);

/// <summary>
/// The Force part that a Renfo for a lift PR opens with, one per chosen lift (ADR 0046): the lift, two warm-up sets,
/// then the working sets of <paramref name="Prescription"/>, loaded from the 1RM. Its cap is
/// <see cref="RenfoPlanner.LiftCapMinutes"/>. The warm-up sets are proposed even when the warm-up feature is off: the
/// page then leaves their flag out.
/// </summary>
/// <param name="Lift">The name of the lift.</param>
/// <param name="OneRepMaxKg">The 1RM the loads come from: recorded, estimated, or the starting base of a lift with neither (<see cref="LiftStart"/>).</param>
/// <param name="Prescription"><see cref="Prescription.Lift"/>, or <see cref="Prescription.DropLift"/> for a lift marked <c>drop</c>.</param>
/// <param name="Sets">The warm-up sets, then the working sets.</param>
public sealed record LiftPart(string Lift, decimal OneRepMaxKg, Prescription Prescription, IReadOnlyList<LiftSet> Sets);

/// <summary>A proposed Renfo (#204): its parts and how long it lasts.</summary>
/// <param name="Blocks">The Renfo parts in order.</param>
/// <param name="Seconds">The estimated length of the parts, the Force parts of the lifts included, the warm-up not included.</param>
public sealed record RenfoProposal(IReadOnlyList<RenfoPart> Blocks, int Seconds)
{
    /// <summary>For a Renfo for lift PRs, the Force part of each lift, done before <see cref="Blocks"/> (ADR 0046); empty for skills.</summary>
    public IReadOnlyList<LiftPart> Lifts { get; init; } = [];

    public IEnumerable<string> Movements => Lifts.Select(l => l.Lift).Concat(Blocks.SelectMany(b => b.Movements));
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
/// <summary>
/// Where a Renfo is proposed for (ADR 0034): the area, and the barbell load a movement would be proposed with, which
/// the area may cap. The load depends on the athlete's history, so whoever proposes works it out.
/// </summary>
/// <param name="Area">The area the athlete will train in.</param>
/// <param name="BarbellKg">The barbell load proposed for a movement with a prescription; null when it has none.</param>
public sealed record AreaFilter(TrainingArea Area, Func<SeedMovement, Prescription, decimal?> BarbellKg)
{
    public bool Allows(SeedMovement movement, Prescription prescription) => Area.Allows(movement, BarbellKg(movement, prescription));
}

public static class RenfoPlanner
{
    public const int MaxSkillsets = 2;
    public const int MaxSkillsPerSkillset = 2;
    public const int MaxMovements = 6;

    /// <summary>The lifts a Renfo for lift PRs is proposed for (ADR 0046).</summary>
    public const int MaxLifts = 2;

    /// <summary>The minutes of the cap of the Force part of a lift (ADR 0046).</summary>
    public const int LiftCapMinutes = 20;

    /// <summary>The warm-up sets of a lift before its working sets (ADR 0046): reps, and the share of the 1RM.</summary>
    private static readonly (int Reps, decimal Share)[] LiftWarmup = [(5, 0.50m), (3, 0.70m)];

    /// <summary>The rest after a warm-up set of a lift (ADR 0045).</summary>
    public const int LiftWarmupRestSeconds = 90;

    /// <summary>The smallest step of a load of a lift: a plate of 1.25 kg each side (ADR 0045).</summary>
    private const decimal LiftStepKg = 2.5m;

    /// <summary>The loaded movements a skill in transfer adds to its practice (#361).</summary>
    public const int MaxLoadedInTransfer = 2;

    /// <summary>The working parts, supersets or movements alone, of a proposal (#321).</summary>
    public const int MaxBlocks = 3;

    /// <summary>The parts of a proposal a muscle is principal in (#321).</summary>
    public const int MaxBlocksPerMuscle = 2;

    /// <summary>
    /// The session lasts at most an hour, warm-up included, when a set or a movement can still be spared: three strength
    /// movements alone in their parts keep their sets and may take a minute more.
    /// </summary>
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
        ["DB Overhead triceps extension"] = new("Bench press", 0.30m),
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
    /// estimated to have (docs/reference/renfo-loads.md). For a held one, the share of the lift's 1RM it is loaded from.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Lift, decimal Share)> BarbellReferences = new Dictionary<string, (string, decimal)>
    {
        ["Barbell row"] = ("Bench press", 0.85m),
        ["Clean pull"] = ("Clean", 0.90m),
        ["Close-grip bench press"] = ("Bench press", 0.95m),
        ["Front rack hold"] = ("Front squat", 1.00m),
        ["Front rack lunge"] = ("Front squat", 0.65m),
        ["Incline bench press"] = ("Bench press", 0.75m),
        ["Jerk dip squat"] = ("Push jerk", 1.05m),
        ["Overhead hold"] = ("Strict press", 1.00m),
        ["Overhead shrug"] = ("Strict press", 0.90m),
        ["Pendlay row"] = ("Bench press", 0.85m),
        ["Pin press"] = ("Bench press", 1.00m),
        ["Snatch balance"] = ("Snatch", 0.90m),
        ["Snatch pull"] = ("Snatch", 0.90m),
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

    /// <summary>
    /// The held movements proposed with a load (#358): a line takes one quantity, so theirs holds the load, the time
    /// being told by their part and timed by the run.
    /// </summary>
    internal static readonly string[] LoadedHolds = [Carry, "Front rack hold", "Overhead hold"];

    /// <summary>A held movement proposed with a load, its line showing the load and the time to hold (#358, #714).</summary>
    public static bool IsLoadedHold(string? name) => LoadedHolds.Contains(name);

    /// <summary>The load of this hold is for each hand.</summary>
    public static bool IsHeldInEachHand(string? name) => name == Carry;

    /// <summary>
    /// By loaded hold whose reference lift has no 1RM, the lift that one is estimated from and the ratio
    /// (docs/reference/lift-links.md; owner, 2026-12-18, #714). For the hold alone: the other supports keep no load.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string From, decimal Ratio)> HoldEstimates = new Dictionary<string, (string, decimal)>
    {
        ["Front rack hold"] = ("Back squat", 0.82m),
    };

    public static bool IsHeld(SeedMovement movement) => movement.Unit == QuantityUnit.Second || movement.Name == Carry;

    /// <summary>
    /// The rope skills, proposed in base whatever the progress until a power type exists (ADR 0035). A constant and not
    /// a mark in the seed: the exception ends with that type.
    /// </summary>
    private static readonly string[] RopeSkills =
        ["single-under", "double-under", "triple-under", "crossover-single-under", "double-under-crossover"];

    /// <summary>The skillset that has no transfer type: burpees, jumps and lunges are limited by conditioning (owner, 2026-12-15).</summary>
    private const string NoTransferSkillset = "cardio";

    /// <summary>Drills, which are not regressions of the strength of a skill: 5 to 10 reps with a short rest.</summary>
    private static readonly string[] Drills = ["Kip swing", "Jump without rope", "Handstand shoulder tap", "Box pike walk"];

    private static readonly IReadOnlyDictionary<string, decimal> NoMaxes = new Dictionary<string, decimal>();

    private static readonly IReadOnlyDictionary<string, RenfoType> NoTypes = new Dictionary<string, RenfoType>();

    /// <summary>
    /// The prescription a movement is proposed with when it works for <paramref name="type"/> (ADR 0035), the first
    /// rule that applies: power for a power movement; base for a held or an isolation movement; strength for one that
    /// works for strength or transfer and can take it; else base.
    /// </summary>
    /// <param name="maxes">The athlete's 1RM in kg, recorded or estimated, by name key of the lift.</param>
    public static Prescription PrescriptionOf(SeedMovement movement, RenfoType type = RenfoType.Base, IReadOnlyDictionary<string, decimal>? maxes = null) =>
        movement.Power ? Prescription.Power
        : type != RenfoType.Base && CanTakeStrength(movement, maxes ?? NoMaxes) ? Prescription.Strength
        : Prescription.Base;

    /// <summary>
    /// Whether a movement can take the strength prescription: it has no mark and is not held, a load can be worked out
    /// from a 1RM (its own for a lift, else that of its reference lift), and for a dumbbell or kettlebell movement 85 %
    /// of its estimated 1RM is not over the heaviest standard bell.
    /// </summary>
    public static bool CanTakeStrength(SeedMovement movement, IReadOnlyDictionary<string, decimal> maxes)
    {
        if (movement.Power || movement.Isolation || IsHeld(movement))
        {
            return false;
        }

        if (movement.IsLift)
        {
            return maxes.ContainsKey(Movement.KeyOf(movement.Name));
        }

        if (BarbellReferences.TryGetValue(movement.Name, out var barbell))
        {
            return maxes.ContainsKey(Movement.KeyOf(barbell.Lift));
        }

        return BellReferences.TryGetValue(movement.Name, out var bell)
            && Standards.For(movement.Implements, QuantityUnit.Kg) is { } kind
            && maxes.TryGetValue(Movement.KeyOf(bell.Lift), out var max)
            && max * bell.Share * Prescription.Strength.LoadShare <= Standards.Values(kind).Max()
            && BellLoad(max, bell, kind, Prescription.Strength) is not null;
    }

    /// <summary>
    /// The movements that build towards a skill, the most useful first, that can be done where the Renfo is (ADR 0034);
    /// all of them without an area.
    /// </summary>
    private static List<SeedMovement> Supports(
        Skill skill, MovementCatalogue movements, IReadOnlyDictionary<string, RenfoType> types, IReadOnlyDictionary<string, decimal> maxes, AreaFilter? at) =>
        Supports(skill.SupportedBy, skill.Fallbacks, types.GetValueOrDefault(skill.Key), movements, maxes, at);

    /// <summary>
    /// The movements of a list of supports that can be done where the Renfo is, worked for <paramref name="type"/>; the
    /// fallback ones only when none of the others can be (#314).
    /// </summary>
    private static List<SeedMovement> Supports(
        IReadOnlyList<SkillSupport> supportedBy, IReadOnlyList<SkillSupport> fallbacks, RenfoType type, MovementCatalogue movements,
        IReadOnlyDictionary<string, decimal> maxes, AreaFilter? at)
    {
        var normal = supportedBy.Select(x => movements.Find(Movement.KeyOf(x.Movement))!);
        if (at is null)
        {
            return [.. normal];
        }

        bool Fits(SeedMovement m) => at.Allows(m, PrescriptionOf(m, type, maxes));

        // #314: the fallback movements only when none of the normal ones can be done here.
        List<SeedMovement> kept = [.. normal.Where(Fits)];
        return kept.Count > 0 ? kept : [.. fallbacks.Select(x => movements.Find(Movement.KeyOf(x.Movement))!).Where(Fits)];
    }

    /// <summary>
    /// The supports of a chosen lift that can be done where the Renfo is (ADR 0046), each worked for strength. Never a
    /// chosen lift, nor a movement of the family of variants of one: a lift is the one variant of its family in the
    /// session, so Front squat is not proposed for Back squat.
    /// </summary>
    private static List<SeedMovement> Supports(
        SeedMovement lift, IReadOnlyList<SeedMovement> lifts, MovementCatalogue movements, IReadOnlyDictionary<string, decimal> maxes, AreaFilter? at) =>
        [.. Supports(lift.SupportedBy, [], RenfoType.Strength, movements, maxes, at).Where(m => lifts.All(l => l.Gesture != m.Gesture))];

    /// <summary>Whether strength can be chosen for a skill: one movement of its list at least can take the strength prescription.</summary>
    public static bool CanTakeStrength(Skill skill, MovementCatalogue movements, IReadOnlyDictionary<string, decimal> maxes) =>
        skill.SupportedBy.Any(s => CanTakeStrength(movements.Find(Movement.KeyOf(s.Movement))!, maxes));

    /// <summary>
    /// The type proposed for a skill from the athlete's progress on it (ADR 0035): base for a rope skill and for an
    /// achieved one; strength for an available one, and for a started one whose goal is 5 or fewer, when the skill can
    /// take it; else base.
    /// </summary>
    public static RenfoType ProposedType(Skill skill, SkillProgress progress, MovementCatalogue movements, IReadOnlyDictionary<string, decimal> maxes) =>
        !RopeSkills.Contains(skill.Key) && CanTransfer(skill) && progress.StateOf(skill) is SkillState.FirstRep or SkillState.InProgress ? RenfoType.Transfer
        : !RopeSkills.Contains(skill.Key) && CanTakeStrength(skill, movements, maxes) && progress.StateOf(skill) switch
        {
            SkillState.Available => true,
            SkillState.FirstRep or SkillState.InProgress => skill.Full <= 5,
            _ => false,
        }
            ? RenfoType.Strength
            : RenfoType.Base;

    /// <summary>Whether transfer can be chosen for a skill: it has regressions, and its skillset is not cardio.</summary>
    public static bool CanTransfer(Skill skill) => !skill.NoRenfo && skill.Skillset != NoTransferSkillset && skill.Regressions.Count > 0;

    /// <summary>
    /// The type of each chosen skill, by skill key: the one asked (<c>base</c>, <c>strength</c> or <c>transfer</c>) when
    /// it can be chosen, else the proposed one. Strength cannot be chosen for a skill that cannot take it, nor
    /// transfer for one of the cardio skillset.
    /// </summary>
    public static IReadOnlyDictionary<string, RenfoType> Types(
        IReadOnlyList<Skill> skills, SkillProgress progress, MovementCatalogue movements, IReadOnlyDictionary<string, decimal> maxes,
        IReadOnlyDictionary<string, string>? asked = null) =>
        skills.ToDictionary(s => s.Key, s => asked?.GetValueOrDefault(s.Key) switch
        {
            "base" => RenfoType.Base,
            "strength" when CanTakeStrength(s, movements, maxes) => RenfoType.Strength,
            "transfer" when CanTransfer(s) => RenfoType.Transfer,
            _ => ProposedType(s, progress, movements, maxes),
        });

    /// <summary>
    /// What a skill in transfer opens with (#361): the skill itself when the athlete has done a rep of it, else its
    /// first regression. Null for a skill with neither, or none of which <paramref name="can"/> be done where the Renfo is.
    /// </summary>
    public static (string Movement, Practice Practice, Prescription Prescription)? PracticeOf(
        Skill skill, SkillProgress progress, MovementCatalogue movements, Func<SeedMovement, bool>? can = null)
    {
        can ??= _ => true;
        return OwnPractice(skill, progress, movements) is { } own && can(movements.Find(Movement.KeyOf(own.Movement))!) ? own
            : skill.Regressions.FirstOrDefault(r => can(movements.Find(Movement.KeyOf(r.Movement))!)) is { } regression ? PracticeOf(skill, regression, movements)
            : null;
    }

    /// <summary>The practice of a regression of a skill, with the prescription of its kind (skill-regressions.md).</summary>
    public static (string Movement, Practice Practice, Prescription Prescription) PracticeOf(Skill skill, SkillRegression regression, MovementCatalogue movements)
    {
        var seed = movements.Find(Movement.KeyOf(regression.Movement))!;
        var kind = Drills.Contains(seed.Name) ? PracticeKind.Drill
            : seed.Name.StartsWith("Negative", StringComparison.Ordinal) ? PracticeKind.Negative
            : IsHeld(seed) ? PracticeKind.ShortHold
            : PracticeKind.Easier;
        return (seed.Name, new Practice(skill.Key, kind, regression.Instruction), PracticePrescription(kind, 0));
    }

    /// <summary>
    /// The practice that a movement is, among the skills in transfer: the skill itself, once a rep is done, or one of
    /// its regressions. Null for any other movement.
    /// </summary>
    public static (Practice Practice, Prescription Prescription)? PracticeOf(
        string movement, IReadOnlyList<Skill> skills, IReadOnlyDictionary<string, RenfoType> types, SkillProgress progress, MovementCatalogue movements)
    {
        foreach (var skill in skills.Where(s => types.GetValueOrDefault(s.Key) == RenfoType.Transfer))
        {
            if (OwnPractice(skill, progress, movements) is { } own && Movement.KeyOf(own.Movement) == Movement.KeyOf(movement))
            {
                return (own.Practice, own.Prescription);
            }

            if (skill.Regressions.FirstOrDefault(r => Movement.KeyOf(r.Movement) == Movement.KeyOf(movement)) is { } regression)
            {
                var (_, practice, prescription) = PracticeOf(skill, regression, movements);
                return (practice, prescription);
            }
        }

        return null;
    }

    private static (string Movement, Practice Practice, Prescription Prescription)? OwnPractice(Skill skill, SkillProgress progress, MovementCatalogue movements)
    {
        var best = progress.LevelOf(skill) ?? 0;
        if (best < 1 || movements.OfSkill(skill) is not { } own)
        {
            return null;
        }

        var kind = RopeSkills.Contains(skill.Key) ? PracticeKind.Rope
            : skill.Goal?.Unit is SkillGoalUnit.Seconds or SkillGoalUnit.Metres ? PracticeKind.Hold
            : PracticeKind.Skill;
        return (own.Name, new Practice(skill.Key, kind), PracticePrescription(kind, best));
    }

    /// <summary>The prescription of a practice of this kind, <paramref name="best"/> being the athlete's best amount of the skill.</summary>
    public static Prescription PracticePrescription(PracticeKind kind, int best)
    {
        var half = Math.Max(1, best / 2);
        return kind switch
        {
            PracticeKind.Skill or PracticeKind.Hold => new Prescription(5, half, half, half, 0m, 120, SetSeconds, Superset: false),
            PracticeKind.Rope => new Prescription(5, half, half, half, 0m, 60, SetSeconds, Superset: false),
            PracticeKind.Negative => new Prescription(5, 1, 1, 3, 0m, 120, SetSeconds, Superset: false),
            PracticeKind.ShortHold => new Prescription(5, 10, 5, 20, 0m, 90, SetSeconds, Superset: false),
            PracticeKind.Drill => new Prescription(5, 5, 5, 10, 0m, 60, SetSeconds, Superset: false),
            _ => new Prescription(4, 5, 3, 6, 0m, 120, SetSeconds, Superset: false),
        };
    }

    /// <summary>
    /// The type a movement works for among the chosen skills (ADR 0035): strength when a skill in strength or in
    /// transfer lists it, else base. One that no chosen skill lists, drawn or picked by hand, works for the type of the
    /// movement it replaces.
    /// </summary>
    public static RenfoType TypeOf(string movement, IReadOnlyList<Skill> skills, IReadOnlyDictionary<string, RenfoType> types, string? replaced = null)
    {
        RenfoType? Listed(string name) =>
            skills.Where(s => s.SupportedBy.Concat(s.Fallbacks).Any(x => Movement.KeyOf(x.Movement) == Movement.KeyOf(name)))
                .Select(s => (RenfoType?)types.GetValueOrDefault(s.Key))
                .OrderByDescending(t => t != RenfoType.Base)
                .FirstOrDefault();

        return Listed(movement) ?? (replaced is null ? null : Listed(replaced)) switch
        {
            null or RenfoType.Base => RenfoType.Base,
            _ => RenfoType.Strength,
        };
    }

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
    /// movement that works towards two. The practices of a skill in transfer, itself and its regressions, work towards it (#1251).
    /// </summary>
    public static IReadOnlyDictionary<string, string> Skillsets(IReadOnlyList<string> skillKeys, SkillCatalogue catalogue, MovementCatalogue movements) =>
        catalogue.All.Where(s => skillKeys.Contains(s.Key))
            .SelectMany(s => new[] { movements.OfSkill(s)?.Name }.OfType<string>()
                .Concat(s.Regressions.Select(x => x.Movement))
                .Concat(s.SupportedBy.Concat(s.Fallbacks).Select(x => x.Movement))
                .Select(name => (Movement: Movement.KeyOf(name), s.Skillset)))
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
    /// <param name="types">The type of each chosen skill, by skill key; base without one.</param>
    /// <param name="maxes">The athlete's 1RM in kg by name key of the lift.</param>
    /// <param name="progress">The athlete's progress: with it, the practice of a skill in transfer is replaced by its other regressions (#361).</param>
    /// <param name="at">Where the Renfo is done: only movements that can be done there are drawn (ADR 0034).</param>
    public static (IReadOnlyList<string> Names, bool Restarted) Alternatives(
        string current, IReadOnlyList<Skill> chosen, SkillCatalogue skills, MovementCatalogue movements,
        IEnumerable<string> inSession, IEnumerable<string> drawn, bool superset = false,
        IReadOnlyDictionary<string, RenfoType>? types = null, IReadOnlyDictionary<string, decimal>? maxes = null, SkillProgress? progress = null,
        AreaFilter? at = null)
    {
        var taken = inSession.Append(current).Select(Movement.KeyOf).ToHashSet();
        var seen = drawn.Select(Movement.KeyOf).ToHashSet();

        // #361: the practice of a skill in transfer is replaced by another regression of that skill.
        if (progress is not null && types is not null && PracticeOf(current, chosen, types, progress, movements) is { } practised)
        {
            var regressions = chosen.Single(s => s.Key == practised.Practice.SkillKey).Regressions
                .Select(r => r.Movement).Distinct().Where(n => !taken.Contains(Movement.KeyOf(n)) && at?.Area.Allows(movements.Find(Movement.KeyOf(n))!) != false).ToList();
            var unseen = regressions.Where(n => !seen.Contains(Movement.KeyOf(n))).ToList();
            return unseen.Count > 0 ? (unseen, false) : (regressions, regressions.Count > 0);
        }

        Prescription Of(SeedMovement m) => PrescriptionOf(m, TypeOf(m.Name, chosen, types ?? NoTypes, current), maxes);
        return Draw(
            current, movements, taken, seen, superset, Of, at,
            own: chosen.SelectMany(s => Supports(s, movements, types ?? NoTypes, maxes ?? NoMaxes, at)),
            any: skills.All.SelectMany(s => Supports(s, movements, types ?? NoTypes, maxes ?? NoMaxes, at)),
            variantsFirst: true);
    }

    /// <summary>
    /// The movements a random draw chooses from to replace <paramref name="current"/> in a Renfo for lift PRs (ADR 0046):
    /// first the supports of the chosen lifts; then the other variants of its family; when none is left, the supports
    /// of any lift that share a principal muscle with it. Each works for strength. Never a chosen lift, nor a movement
    /// of the family of one, nor one of the session, and otherwise as <see cref="Alternatives"/>.
    /// </summary>
    /// <param name="lifts">The chosen lifts (<see cref="ChooseLifts"/>).</param>
    public static (IReadOnlyList<string> Names, bool Restarted) AlternativesForLifts(
        string current, IReadOnlyList<SeedMovement> lifts, MovementCatalogue movements, IEnumerable<string> inSession, IEnumerable<string> drawn,
        IReadOnlyDictionary<string, decimal> maxes, bool superset = false, AreaFilter? at = null)
    {
        var taken = inSession.Append(current).Concat(lifts.Select(l => l.Name)).Select(Movement.KeyOf).ToHashSet();
        Prescription Of(SeedMovement m) => PrescriptionOf(m, RenfoType.Strength, maxes);
        return Draw(
            current, movements, taken, drawn.Select(Movement.KeyOf).ToHashSet(), superset, Of, at,
            own: lifts.SelectMany(l => Supports(l, lifts, movements, maxes, at)),
            any: movements.All.Where(m => m.SupportedBy.Count > 0).SelectMany(l => Supports(l, lifts, movements, maxes, at)),
            variantsFirst: false);
    }

    /// <summary>
    /// The draw of <see cref="Alternatives"/> and <see cref="AlternativesForLifts"/>: the first tier with a movement not
    /// drawn yet, among the variants of the family of the replaced one, the supports of what was chosen
    /// (<paramref name="own"/>) and those of <paramref name="any"/> that share a principal muscle with it.
    /// </summary>
    private static (IReadOnlyList<string> Names, bool Restarted) Draw(
        string current, MovementCatalogue movements, HashSet<string> taken, HashSet<string> seen, bool superset, Func<SeedMovement, Prescription> of,
        AreaFilter? at, IEnumerable<SeedMovement> own, IEnumerable<SeedMovement> any, bool variantsFirst)
    {
        var replaced = movements.Find(Movement.KeyOf(current));
        var muscles = replaced?.Muscles.Principal ?? [];
        var gestures = taken.Select(movements.Find).OfType<SeedMovement>().Select(m => m.Gesture).ToHashSet();
        bool Fits(SeedMovement m) => (!superset || replaced is null || of(m) == of(replaced)) && (at is null || at.Allows(m, of(m)));
        List<string> Free(IEnumerable<SeedMovement> from) =>
            [.. from.Where(m => !gestures.Contains(m.Gesture) && Fits(m)).Select(m => m.Name).Distinct()];

        List<string> variants = replaced?.VariantOf is { } family
            ? [.. movements.All.Where(m => m.VariantOf == family && !taken.Contains(Movement.KeyOf(m.Name)) && Fits(m)).Select(m => m.Name)]
            : [];
        var supports = Free(own);
        var similar = Free(any).Where(n => movements.Find(Movement.KeyOf(n))!.Muscles.Principal.Intersect(muscles).Any()).ToList();
        var tiers = variantsFirst ? new[] { variants, supports, similar } : [supports, variants, similar];
        foreach (var tier in tiers)
        {
            var fresh = tier.Where(n => !seen.Contains(Movement.KeyOf(n))).ToList();
            if (fresh.Count > 0)
            {
                return (fresh, false);
            }
        }

        return (tiers.FirstOrDefault(t => t.Count > 0) ?? [], true);
    }

    /// <summary>
    /// At most <see cref="MaxMovements"/> movements in at most <see cref="MaxBlocks"/> parts, at least one per skill, a
    /// shared one once with the strength prescription when one of its skills is in strength, and one of a family of
    /// variants (<see cref="OneVariant"/>): each skill first takes its most useful movement that keeps the limits unless it already has one,
    /// one that leaves each skill after it a movement that keeps them when the first does not (#529),
    /// then the skills take their next ones in turn, those that would break a limit left out. A skill none of whose
    /// movements keeps them still takes its first one. Movements that no skill depends on are dropped, the last first,
    /// until the session fits in <see cref="MaxSeconds"/>, the athlete's rest between parts counted before each (#332)
    /// and each part with the sets and the rest of its prescription.
    /// </summary>
    /// <param name="types">The type of each skill, by skill key (<see cref="Types"/>); base without one.</param>
    /// <param name="maxes">The athlete's 1RM in kg, recorded or estimated, by name key of the lift: what tells whether a movement can take strength.</param>
    /// <param name="at">Where the Renfo is done (ADR 0034): only movements that can be done there are proposed; none when nothing can.</param>
    public static RenfoProposal For(
        IReadOnlyList<Skill> skills, MovementCatalogue movements, int warmupSeconds = WarmupSeconds, int setupSeconds = SetupSeconds,
        IReadOnlyDictionary<string, RenfoType>? types = null, IReadOnlyDictionary<string, decimal>? maxes = null, SkillProgress? progress = null,
        AreaFilter? at = null)
    {
        types ??= NoTypes;
        maxes ??= NoMaxes;
        Func<SeedMovement, bool>? can = at is null ? null : m => at.Area.Allows(m);
        // #361: a skill in transfer opens with its practice, in a part of its own, counted in the movements, the parts and the hour.
        var practices = progress is null ? [] : skills
            .Where(s => types.GetValueOrDefault(s.Key) == RenfoType.Transfer && PracticeOf(s, progress, movements, can) is not null)
            .Select(s => PracticeOf(s, progress, movements, can)!.Value)
            .DistinctBy(p => p.Movement)
            .Select(p => new RenfoPart([p.Movement], p.Prescription, p.Practice))
            .ToList();
        var supports = OneVariant([.. skills.Select(s => (Supports(s, movements, types, maxes, at), types.GetValueOrDefault(s.Key) != RenfoType.Base))], maxes)
            .Select((own, i) => types.GetValueOrDefault(skills[i].Key) == RenfoType.Transfer && progress is not null ? own.Take(MaxLoadedInTransfer).ToList() : own)
            .ToList();
        Prescription Of(string name) => PrescriptionOf(movements.Find(Movement.KeyOf(name))!, TypeOf(name, skills, types), maxes);
        return Fill(supports, Of, movements, practices, [], warmupSeconds, setupSeconds);
    }

    /// <summary>
    /// A Renfo for one or two lift PRs (ADR 0046): the Force part of each lift first (<see cref="LiftPartOf"/>), then
    /// Renfo parts of their supports as <see cref="For"/> makes them for skills, each support worked for strength. The
    /// Force parts count in the limits: with one lift up to two Renfo parts and four supports, with two lifts one Renfo
    /// part, and the hour with the general warm-up.
    /// </summary>
    /// <param name="lifts">The chosen lifts (<see cref="ChooseLifts"/>), each with a 1RM in <paramref name="liftMaxes"/>.</param>
    /// <param name="maxes">The athlete's 1RM in kg, recorded or estimated, by name key of the lift: what the supports are loaded from. A lift without one of its own is not in it.</param>
    /// <param name="liftMaxes">The 1RM in kg the chosen lifts are loaded from, by name key (<see cref="LiftStart"/>): the athlete's own, an estimate or a starting base. Only the lifts use it.</param>
    /// <param name="barKg">The athlete's bar: no load of a lift is under it.</param>
    /// <param name="at">Where the Renfo is done (ADR 0034): only supports that can be done there are proposed.</param>
    public static RenfoProposal ForLifts(
        IReadOnlyList<SeedMovement> lifts, MovementCatalogue movements, IReadOnlyDictionary<string, decimal> maxes,
        IReadOnlyDictionary<string, decimal> liftMaxes, decimal barKg, int warmupSeconds = WarmupSeconds, int setupSeconds = SetupSeconds, AreaFilter? at = null)
    {
        var parts = lifts.Select(l => liftMaxes.TryGetValue(Movement.KeyOf(l.Name), out var max)
            ? LiftPartOf(l, max, barKg)
            : throw new ArgumentException($"'{l.Name}' has no 1RM to load it from.", nameof(lifts))).ToList();
        var supports = OneVariant([.. lifts.Select(l => (Supports(l, lifts, movements, maxes, at), true))], maxes);
        Prescription Of(string name) => PrescriptionOf(movements.Find(Movement.KeyOf(name))!, RenfoType.Strength, maxes);
        return Fill(supports, Of, movements, [], parts, warmupSeconds, setupSeconds);
    }

    /// <summary>
    /// The movements chosen from the lists of supports, as <see cref="For"/> says, after the parts that open the session:
    /// the practices of skills in transfer, or the Force parts of lifts. These count in the movements, the parts and the hour.
    /// </summary>
    private static RenfoProposal Fill(
        List<List<string>> supports, Func<string, Prescription> prescriptionOf, MovementCatalogue movements, List<RenfoPart> practices,
        List<LiftPart> lifts, int warmupSeconds, int setupSeconds)
    {
        var opening = practices.Count + lifts.Count;
        var room = Math.Max(1, MaxMovements - opening);
        var blocksLeft = Math.Max(1, MaxBlocks - opening);
        var liftSeconds = lifts.Sum(l => setupSeconds + LiftSeconds(l));
        var chosen = new List<string>();

        bool KeepsAfter(List<string> from, string candidate)
        {
            var (now, then) = (Arrange(from, movements, prescriptionOf, blocksLeft), Arrange([.. from, candidate], movements, prescriptionOf, blocksLeft));
            return then.Extra == 0 && then.Forced <= now.Forced && then.Excess <= now.Excess;
        }

        bool Keeps(string candidate) => KeepsAfter(chosen, candidate);

        for (var i = 0; i < supports.Count; i++)
        {
            var own = supports[i];
            if (own.Count > 0 && !own.Any(chosen.Contains))
            {
                // A movement that leaves each list after it one that keeps the limits, when there is one.
                bool LeavesRoom(string candidate)
                {
                    List<string> then = [.. chosen, candidate];
                    return supports.Skip(i + 1).All(next => next.Count == 0 || next.Any(then.Contains) || next.Any(m => KeepsAfter(then, m)));
                }

                var first = own.FirstOrDefault(Keeps);
                chosen.Add(first is null || LeavesRoom(first) ? first ?? own[0] : own.FirstOrDefault(m => Keeps(m) && LeavesRoom(m)) ?? first);
            }
        }

        for (var added = true; added && chosen.Count < room;)
        {
            added = false;
            foreach (var own in supports)
            {
                if (chosen.Count < room && own.FirstOrDefault(m => !chosen.Contains(m) && Keeps(m)) is { } next)
                {
                    chosen.Add(next);
                    added = true;
                }
            }
        }

        while (true)
        {
            var blocks = Arrange(chosen, movements, prescriptionOf, blocksLeft).Blocks;
            var seconds = liftSeconds + practices.Concat(blocks).Sum(b => setupSeconds + (b.Prescription.Sets * ((b.Movements.Count * b.Prescription.SetSeconds) + b.Prescription.RestSeconds)));
            var spare = chosen.LastOrDefault(m => supports.All(own => !own.Contains(m) || own.Count(chosen.Contains) > 1));
            if (seconds + warmupSeconds <= MaxSeconds || spare is null)
            {
                return new RenfoProposal([.. practices, .. blocks], seconds) { Lifts = lifts };
            }

            chosen.Remove(spare);
        }
    }

    /// <summary>
    /// The list of each skill or lift with one movement a family of variants (ADR 0035), at the place of the first of
    /// them. A list worked in base keeps its first variant; one worked in strength (<c>Strong</c>) the first that can
    /// take the strength prescription, else the first. When two lists keep different variants, that of a list in
    /// strength wins over that of a list in base, else that of the first; the other counts it as its own.
    /// </summary>
    private static List<List<string>> OneVariant(IReadOnlyList<(List<SeedMovement> Supports, bool Strong)> lists, IReadOnlyDictionary<string, decimal> maxes)
    {
        var kept = new Dictionary<string, string>();
        foreach (var (supports, strong) in lists.OrderByDescending(l => l.Strong))
        {
            foreach (var family in supports.ToLookup(m => m.Gesture))
            {
                var variant = (strong ? family.FirstOrDefault(m => CanTakeStrength(m, maxes)) : null) ?? family.First();
                kept.TryAdd(family.Key, variant.Name);
            }
        }

        return [.. lists.Select(l => l.Supports.ToLookup(m => m.Gesture).Select(family => kept[family.Key]).ToList())];
    }

    /// <summary>
    /// The Force part of a lift (ADR 0046): 5 reps at 50 % and 3 at 70 % of the 1RM, flagged as warm-up, then the sets
    /// of <see cref="Prescription.Lift"/>, or of <see cref="Prescription.DropLift"/> for a lift marked <c>drop</c>. Each
    /// load is to the nearest 2.5 kg and never under the athlete's bar.
    /// </summary>
    public static LiftPart LiftPartOf(SeedMovement lift, decimal oneRepMaxKg, decimal barKg)
    {
        var prescription = lift.Drop ? Prescription.DropLift : Prescription.Lift;
        decimal Load(decimal share) =>
            Math.Max(barKg, Math.Round(oneRepMaxKg * share / LiftStepKg, MidpointRounding.AwayFromZero) * LiftStepKg);
        IEnumerable<LiftSet> warmup = LiftWarmup.Select(w => new LiftSet(w.Reps, Load(w.Share), IsWarmup: true));
        var working = Enumerable.Repeat(new LiftSet(prescription.Reps, Load(prescription.LoadShare), IsWarmup: false), prescription.Sets);
        return new LiftPart(lift.Name, oneRepMaxKg, prescription, [.. warmup, .. working]);
    }

    /// <summary>
    /// The length of the Force part of a lift, the setup before it not included: each set takes its
    /// <see cref="Prescription.SetSeconds"/> and is followed by its rest, 90 s after a warm-up set (ADR 0046).
    /// </summary>
    private static int LiftSeconds(LiftPart part) =>
        part.Sets.Sum(s => part.Prescription.SetSeconds + (s.IsWarmup ? LiftWarmupRestSeconds : part.Prescription.RestSeconds));

    /// <summary>
    /// The lifts of these names, in the order given, for a Renfo for their PR (ADR 0046): one or two, each offered for
    /// a Renfo (it has supports). None needs a record: one without starts from an estimate or a base (<see cref="LiftStart"/>).
    /// Null when the choice breaks one of these rules. Two lifts that interfere are not refused: the plan page warns.
    /// </summary>
    public static IReadOnlyList<SeedMovement>? ChooseLifts(IReadOnlyList<string> names, MovementCatalogue movements)
    {
        var keys = names.Select(Movement.KeyOf).ToList();
        List<SeedMovement> lifts = [.. keys.Select(movements.Find).OfType<SeedMovement>()];
        return lifts.Count is >= 1 and <= MaxLifts && lifts.Count == keys.Count && keys.Distinct().Count() == keys.Count
            && lifts.All(l => l.IsLift && l.SupportedBy.Count > 0)
                ? lifts
                : null;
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
    /// (ADR 0035). The strength parts come first, then the power parts, then the base parts, and in each prescription
    /// the movements left alone come last.
    /// </summary>
    private static Arrangement Arrange(IReadOnlyList<string> names, MovementCatalogue movements, Func<string, Prescription> prescriptionOf, int maxBlocks = MaxBlocks)
    {
        MuscleLevels Muscles(string name) => movements.Find(Movement.KeyOf(name))!.Muscles;
        var prescriptions = names.ToDictionary(n => n, prescriptionOf);
        Prescription Of(string name) => prescriptions[name];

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
            var score = (Math.Max(0, blocks.Count - maxBlocks), forced, excess, -pairs.Count, overlap);
            return (Blocks: blocks, Score: score);
        }).MinBy(a => a.Score);

        var parts = best.Blocks.Select(b => new RenfoPart(b, Of(b[0])))
            .OrderBy(b => b.Prescription == Prescription.Strength ? 0 : b.Prescription == Prescription.Power ? 1 : 2)
            .ThenByDescending(b => b.Movements.Count);
        return new Arrangement([.. parts], best.Score.Item1, best.Score.forced, best.Score.excess);
    }
}
