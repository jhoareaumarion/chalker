namespace Chalker.Domain;

/// <summary>One training session on a date, made of one or more parts (#26, ADR 0006).</summary>
public sealed class Session
{
    public const int NotesMaxLength = 2000;

    /// <summary>The lowest and highest rating of the effort of a session (#391).</summary>
    public const int MinRpe = 1, MaxRpe = 10;

    /// <summary>For EF Core, which reads the properties.</summary>
    private Session()
    {
    }

    private Session(Guid id, DateOnly performedOn, TimeOnly performedAt, string? notes, DateTimeOffset now)
    {
        Id = id;
        PerformedOn = performedOn;
        PerformedAt = performedAt;
        Notes = notes;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public DateOnly PerformedOn { get; private set; }

    /// <summary>The time of day, to the minute, as entered: wall-clock time with no zone (#122, ADR 0018).</summary>
    public TimeOnly PerformedAt { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>
    /// How hard the athlete found the whole session, from <see cref="MinRpe"/> to <see cref="MaxRpe"/> (#391,
    /// ADR 0037); null when not rated, and always for a plan.
    /// </summary>
    public short? Rpe { get; private set; }

    /// <summary>
    /// How long the whole session lasted, rests, warm-up and cool-down included (#897, ADR 0061); null when unknown, for
    /// a session done before and always for a plan (ADR 0029). <see cref="DurationSource"/> says where it comes from.
    /// </summary>
    public int? DurationSeconds { get; private set; }

    /// <summary>Where <see cref="DurationSeconds"/> comes from; null when there is no duration.</summary>
    public DurationSource? DurationSource { get; private set; }

    /// <summary>
    /// A run's duration, from its start to its end taken on the phone (#897). A plan has none, and a typed duration is
    /// never overwritten by a run. False when nothing changed.
    /// </summary>
    public bool TimeRun(int seconds, DateTimeOffset now)
    {
        if (IsPlanned || DurationSource == Chalker.Domain.DurationSource.Typed || seconds <= 0)
        {
            return false;
        }

        DurationSeconds = seconds;
        DurationSource = Chalker.Domain.DurationSource.Run;
        UpdatedAt = now;
        return true;
    }

    /// <summary>The longest duration typed or timed, in seconds: a day.</summary>
    public const int MaxDurationSeconds = 86400;

    /// <summary>
    /// The duration the athlete types or corrects (#906, ADR 0061 section 3): it is kept as typed, and a run or a watch
    /// never overwrites it. False, and nothing changes, for a plan or a duration out of 1 s to a day.
    /// </summary>
    public bool TypeDuration(int seconds, DateTimeOffset now)
    {
        if (IsPlanned || seconds is <= 0 or > MaxDurationSeconds)
        {
            return false;
        }

        if (DurationSeconds != seconds || DurationSource != Chalker.Domain.DurationSource.Typed)
        {
            DurationSeconds = seconds;
            DurationSource = Chalker.Domain.DurationSource.Typed;
            UpdatedAt = now;
        }

        return true;
    }

    /// <summary>
    /// « Prendre 52 min » (#906): drops the typed duration, so that the linked workout's counts again (#901). A duration
    /// from the run stays. False when none was typed.
    /// </summary>
    public bool DropTypedDuration(DateTimeOffset now)
    {
        if (DurationSource != Chalker.Domain.DurationSource.Typed)
        {
            return false;
        }

        DurationSeconds = null;
        DurationSource = null;
        UpdatedAt = now;
        return true;
    }

    /// <summary>Sets or erases the rating of a done session (#391); a plan has none.</summary>
    public void Rate(int? rpe, DateTimeOffset now)
    {
        var rating = IsPlanned ? null : Rating(rpe);
        if (rating != Rpe)
        {
            Rpe = rating;
            UpdatedAt = now;
        }
    }

    /// <summary>
    /// Marks the part at <paramref name="position"/> of a done session as an attempt of a version of a benchmark of its
    /// type (#602, ADR 0047), or clears the mark when <paramref name="benchmark"/> is null. False, and nothing changes,
    /// for a plan, a position without a part, or a part of another type than the benchmark's.
    /// </summary>
    public bool MarkPart(int position, Benchmark? benchmark, BenchmarkLevel version, DateTimeOffset now)
    {
        var part = IsPlanned ? null : Parts.FirstOrDefault(p => p.Position == position);
        if (part is null || (benchmark is not null && !benchmark.Fits(part)))
        {
            return false;
        }

        if (benchmark is null)
        {
            part.Unmark();
        }
        else
        {
            part.MarkAttempt(benchmark, version);
        }

        UpdatedAt = now;
        return true;
    }

    private static short? Rating(int? rpe) => rpe is >= MinRpe and <= MaxRpe ? (short)rpe.Value : null;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the session was last saved (#34).</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// The session is planned and not yet validated (#204, ADR 0029): it has no result and counts in no statistic,
    /// record or muscle total. Saving it on its date or after makes it a done session.
    /// </summary>
    public bool IsPlanned { get; private set; }

    /// <summary>
    /// The keys of the skills the plan was proposed for (#298), which colour its run. Empty for any other session.
    /// </summary>
    public string[] PlannedSkills { get; private set; } = [];

    /// <summary>
    /// The key of the training area the session was proposed for (#313, ADR 0034); null for a session saved before, for
    /// which nothing is filtered. A key is never renamed or removed, and an unknown one counts as none.
    /// </summary>
    public string? AreaKey { get; private set; }

    public const int AreaKeyMaxLength = 40;

    /// <summary>
    /// The movement ids of the lifts a proposed Renfo was made for (ADR 0046), which name its run and colour it. Empty
    /// for any other session; <see cref="PlannedSkills"/> is empty for such a plan.
    /// </summary>
    public Guid[] PlannedLifts { get; private set; } = [];

    /// <summary>Keeps the skills a proposed Renfo was made for, and the area it was made for.</summary>
    public void PlanFor(IEnumerable<Skill> skills, string? areaKey = null)
    {
        PlannedSkills = [.. skills.Select(s => s.Key)];
        PlannedLifts = [];
        AreaKey = areaKey;
    }

    /// <summary>Keeps the lifts a proposed Renfo for their PR was made for (ADR 0046), and the area it was made for.</summary>
    public void PlanForLifts(IEnumerable<Guid> liftIds, string? areaKey = null)
    {
        PlannedLifts = [.. liftIds];
        PlannedSkills = [];
        AreaKey = areaKey;
    }

    /// <summary>When the reminder of an hour before the plan was sent; null until then (ADR 0031).</summary>
    public DateTimeOffset? RemindedBeforeAt { get; private set; }

    /// <summary>When the reminder to complete the plan was sent, an hour after its time; null until then (ADR 0031).</summary>
    public DateTimeOffset? RemindedAfterAt { get; private set; }

    /// <summary>How long before and after the time of a plan its reminders are due.</summary>
    public static readonly TimeSpan ReminderDelay = TimeSpan.FromHours(1);

    /// <summary>A reminder to complete a plan is not sent later than this after it was due.</summary>
    public static readonly TimeSpan ReminderExpiry = TimeSpan.FromHours(12);

    /// <summary>
    /// The reminder to send at <paramref name="now"/> for a plan that starts at <paramref name="start"/>, if any
    /// (ADR 0031). The first is of no use once the session has started; the second expires too.
    /// </summary>
    public SessionReminder? ReminderDue(DateTimeOffset start, DateTimeOffset now)
    {
        if (!IsPlanned)
        {
            return null;
        }

        if (RemindedBeforeAt is null && now >= start - ReminderDelay && now < start)
        {
            return SessionReminder.Before;
        }

        var after = start + ReminderDelay;
        return RemindedAfterAt is null && now >= after && now < after + ReminderExpiry ? SessionReminder.After : null;
    }

    /// <summary>
    /// The sets as planned, kept when a plan becomes a done session (#322) and never changed after: what was done is in
    /// <see cref="Parts"/>. Empty for a plan and for a session that never was one. They count nowhere.
    /// </summary>
    public List<PlannedSet> PlannedSets { get; private set; } = [];

    /// <summary>Records the plan as its sets, one per step of a run that is not a rest, before it stops being one.</summary>
    /// <param name="held">By the index of a step of the run, the seconds a loaded hold was held (#358).</param>
    private void KeepPlan(IReadOnlyDictionary<int, int>? held = null) => PlannedSets.AddRange(SessionRun.Steps(this)
        .Select((s, index) => (Step: s, Index: index))
        .Where(x => x.Step.Kind != RunStepKind.Rest && x.Step.MovementId is not null)
        .Select((x, i) => new PlannedSet(i, x.Step, held is not null && held.TryGetValue(x.Index, out var seconds) ? seconds : null)));

    /// <summary>The parts, in no particular order: sort by <see cref="SessionPart.Position"/>.</summary>
    public List<SessionPart> Parts { get; private set; } = [];

    /// <summary>A session from input already checked by <see cref="SessionInput.Validate"/>; parts keep the order given.</summary>
    public static Session Create(SessionInput.Valid input, DateTimeOffset now)
    {
        var session = new Session(Guid.CreateVersion7(now), input.PerformedOn, input.PerformedAt, input.Notes, now) { IsPlanned = input.Planned, Rpe = input.Planned ? null : Rating(input.Rpe) };
        for (var i = 0; i < input.Parts.Count; i++)
        {
            input.Parts[i].Place(session.Id, i, now);
            session.Parts.Add(input.Parts[i]);
        }

        return session;
    }

    /// <summary>
    /// A plan whose parts give way to <paramref name="part"/> before a run (#909): nothing else changes, and its
    /// <see cref="UpdatedAt"/> stays, which a run is checked against.
    /// </summary>
    internal void ReplacePartsWith(SessionPart part)
    {
        Parts.Clear();
        part.Place(Id, 0, UpdatedAt);
        Parts.Add(part);
    }

    /// <summary>A plan done as it was written (#266): only its date, time and state change.</summary>
    internal void Complete(DateOnly on, TimeOnly at, DateTimeOffset now, IReadOnlyDictionary<int, int>? held = null)
    {
        KeepPlan(held);
        PerformedOn = on;
        PerformedAt = at;
        IsPlanned = false;
        UpdatedAt = now;
    }

    /// <summary>
    /// Corrects the session (#34) with input already checked by <see cref="SessionInput.Validate"/>. Its parts are
    /// replaced as a whole (ADR 0006); <see cref="CreatedAt"/> does not change.
    /// </summary>
    public void Replace(SessionInput.Valid input, DateTimeOffset now, IReadOnlyDictionary<int, int>? held = null)
    {
        if (IsPlanned && !input.Planned)
        {
            KeepPlan(held);
        }

        // A plan moved to another time is reminded again.
        if (input.PerformedOn != PerformedOn || input.PerformedAt != PerformedAt)
        {
            RemindedBeforeAt = null;
            RemindedAfterAt = null;
        }

        PerformedOn = input.PerformedOn;
        PerformedAt = input.PerformedAt;
        Notes = input.Notes;
        IsPlanned = input.Planned;
        Rpe = input.Planned ? null : Rating(input.Rpe);
        if (input.Planned)
        {
            DurationSeconds = null;
            DurationSource = null;
        }

        Parts.Clear();
        for (var i = 0; i < input.Parts.Count; i++)
        {
            input.Parts[i].Place(Id, i, now);
            Parts.Add(input.Parts[i]);
        }

        UpdatedAt = now;
    }
}

/// <summary>One set of a plan as it was when the session was done (#322).</summary>
public sealed class PlannedSet
{
    private PlannedSet()
    {
    }

    internal PlannedSet(int position, RunStep step, int? heldSeconds = null)
    {
        Id = Guid.CreateVersion7();
        Position = position;
        MovementId = step.MovementId!.Value;
        Reps = (short?)step.Reps;
        LoadKg = step.LoadKg;
        Pair = step.Pair;
        Seconds = step.Seconds;
        HeldSeconds = heldSeconds;
        IsWarmup = step.Part.IsWarmup || step.Line?.IsWarmup == true || step.Force?.IsWarmup == true;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid SessionId { get; private set; }

    /// <summary>The order in which the plan had the sets, from 0.</summary>
    public int Position { get; private set; }

    public Guid MovementId { get; private set; }

    public short? Reps { get; private set; }

    /// <summary>The planned load; for a pair, of one bell. Null when the plan gave none.</summary>
    public decimal? LoadKg { get; private set; }

    public bool Pair { get; private set; }

    /// <summary>The time of an effort, when the set had one.</summary>
    public int? Seconds { get; private set; }

    /// <summary>The seconds a loaded hold was really held in the run, when it was done there (#358).</summary>
    public int? HeldSeconds { get; private set; }

    public bool IsWarmup { get; private set; }
}

/// <summary>The two notifications of a planned session (ADR 0031).</summary>
public enum SessionReminder
{
    Before,
    After,
}

/// <summary>
/// Where a part came from. Stored as text: <c>manual</c>, or <c>image</c> for a part read from a whiteboard photo (#462,
/// ADR 0041); <c>text</c> is reserved for the deferred paste (ADR 0008).
/// </summary>
public enum PartSource
{
    Manual,
    Image,
}

/// <summary>Where the duration of a session comes from (#897, ADR 0061): the run, or typed by the athlete.</summary>
public enum DurationSource
{
    Run,
    Typed,
}

/// <summary>
/// One block of a session (ADR 0006): one class per type, all in one table. Parts are replaced as a whole when
/// the session is edited, so nothing refers to a part by its identifier.
/// </summary>
public abstract class SessionPart
{
    public const int DescriptionMaxLength = 2000;

    /// <summary>For EF Core, which reads the properties.</summary>
    protected SessionPart()
    {
    }

    protected SessionPart(string? description)
    {
        Description = description;
        SourceKind = PartSource.Manual;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid SessionId { get; private set; }

    /// <summary>0 to 9, unique within the session.</summary>
    public short Position { get; private set; }

    /// <summary>
    /// The workout text as the athlete typed it, line breaks kept. Null for a Strength part, for a rest, and for a WOD part
    /// described by its movement lines only (#91).
    /// </summary>
    public string? Description { get; private set; }

    public PartSource SourceKind { get; private set; }

    /// <summary>How many times the part was done, 1 to 10 (#101); always 1 for a Free-form part and for a rest.</summary>
    public short Times { get; private set; } = 1;

    /// <summary>The most times a part can be repeated (#101).</summary>
    public const int MaxTimes = 10;

    internal void Repeat(int times) => Times = (short)times;

    /// <summary>
    /// The rounds of each block in order, 1 to 99 each, when the part is made of blocks (ADR 0053, #744): "3 rounds of A
    /// and B, then 2 rounds of C" is 3, 2, and each line says its <see cref="PartMovement.Block"/>. Null for a part
    /// without blocks, as all were before; a part with blocks is done once (<see cref="Times"/> is 1). Read
    /// <see cref="Blocks"/> rather than this.
    /// </summary>
    public short[]? BlockRounds { get; private set; }

    /// <summary>The rounds of each block of a part made of blocks, lessened before a run (#909).</summary>
    internal void RoundBlocks(short[] rounds) => BlockRounds = rounds;

    /// <summary>The most rounds of a block (ADR 0053).</summary>
    public const int MaxBlockRounds = 99;

    /// <summary>
    /// The lines of the part by block, in order. A part without blocks is one block holding every line: done once for a
    /// For Time, <see cref="Times"/> times for a Renfo, whose rounds were always its count (ADR 0053, #746). A Renfo of one
    /// block is so saved, with no blocks, when its rounds are at most <see cref="MaxTimes"/>.
    /// </summary>
    public IReadOnlyList<PartBlock> Blocks()
    {
        var lines = Lines();
        return BlockRounds is { } rounds
            ? [.. rounds.Select((count, block) => new PartBlock(count, [.. lines.Where(line => line[0].Block == block)]))]
            : [new PartBlock(this is AccessoryPart ? Times : 1, lines)];
    }

    /// <summary>How many times a line is done in a Renfo: the rounds of its block, or <see cref="Times"/> without blocks.</summary>
    public int RoundsOf(PartMovement line) => BlockRounds is { } rounds ? rounds[line.Block] : Times;

    /// <summary>
    /// The part was flagged as warm-up. The flag means something only when <see cref="CanBeWarmup"/>: a warm-up part
    /// then counts nothing in the muscle map (ADR 0020). Never set on a Free-form part.
    /// </summary>
    public bool IsWarmup { get; private set; }

    /// <summary>
    /// Only a Strength or Renfo part, and their sets, can be a warm-up. An AMRAP, For Time or EMOM counts in full,
    /// whatever flags it kept from before (ADR 0028).
    /// </summary>
    public bool CanBeWarmup => this is StrengthPart or AccessoryPart;

    internal void MarkWarmup() => IsWarmup = true;

    /// <summary>
    /// The text the part was read from, never changed by an edit (ADR 0006): for an <see cref="PartSource.Image"/>
    /// part, the block's text as the reading gave it (#462); null for a <see cref="PartSource.Manual"/> part.
    /// </summary>
    public string? SourceText { get; private set; }

    /// <summary>Marks the part as read from a whiteboard photo, from the block's text as read (#462, ADR 0041).</summary>
    internal void ReadFromImage(string text)
    {
        SourceKind = PartSource.Image;
        SourceText = text;
    }

    /// <summary>
    /// The key of the benchmark this part is an attempt of (ADR 0047), with <see cref="BenchmarkVersion"/>; null for a
    /// part that is not one. Only an AMRAP, For Time or EMOM part of the benchmark's type is marked. A key the catalogue
    /// no longer has leaves the part an ordinary one.
    /// </summary>
    public string? BenchmarkKey { get; private set; }

    /// <summary>The version of the benchmark this part is an attempt of; set exactly when <see cref="BenchmarkKey"/> is.</summary>
    public BenchmarkLevel? BenchmarkVersion { get; private set; }

    /// <summary>
    /// Records the part as an attempt of one version of a benchmark (ADR 0047): its result is the part's score, on the
    /// session's date. Throws when the part is not of the benchmark's type.
    /// </summary>
    public void MarkAttempt(Benchmark benchmark, BenchmarkLevel version)
    {
        if (!benchmark.Fits(this))
        {
            throw new InvalidOperationException($"A {GetType().Name} cannot be an attempt of '{benchmark.Key}', a {benchmark.Type} benchmark.");
        }

        BenchmarkKey = benchmark.Key;
        BenchmarkVersion = version;
    }

    /// <summary>Makes the part an ordinary one again.</summary>
    public void Unmark()
    {
        BenchmarkKey = null;
        BenchmarkVersion = null;
    }

    /// <summary>Takes the marks of <paramref name="plan"/>: its source, its benchmark version and its warm-up flag.</summary>
    internal void KeepMarks(SessionPart plan)
    {
        SourceKind = plan.SourceKind;
        SourceText = plan.SourceText;
        BenchmarkKey = plan.BenchmarkKey;
        BenchmarkVersion = plan.BenchmarkVersion;
        IsWarmup |= plan.IsWarmup;
    }

    /// <summary>Whether an AMRAP, a For Time or an EMOM has its score; a part of a plan has none yet (ADR 0049).</summary>
    public virtual bool HasScore => false;

    /// <summary>
    /// Takes the score of <paramref name="scored"/>, a part of the same type, keeping everything else: a planned WOD
    /// done in a run (ADR 0049).
    /// </summary>
    internal virtual void TakeScore(SessionPart scored) =>
        throw new InvalidOperationException($"A {GetType().Name} has no score to take.");

    /// <summary>
    /// The catalogue movements listed on an AMRAP, For Time or EMOM part (#60, ADR 0013), at most 15, in no
    /// particular order: one row per set of a line (#138), see <see cref="Lines"/>.
    /// </summary>
    public List<PartMovement> Movements { get; private set; } = [];

    /// <summary>The movement lines in order, each as its sets in order (#138).</summary>
    public IReadOnlyList<IReadOnlyList<PartMovement>> Lines() =>
        [.. Movements.GroupBy(m => m.Position).OrderBy(line => line.Key).Select(line => (IReadOnlyList<PartMovement>)[.. line.OrderBy(m => m.SetPosition)])];

    internal void Place(Guid sessionId, int position, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        SessionId = sessionId;
        Position = (short)position;
    }

    /// <summary>
    /// Lists the lines, each as its sets in order; a set of a rest line carries its own rest (#561). The first
    /// <paramref name="buyIn"/> lines are the buy-in of an AMRAP (#750); <paramref name="intervals"/> are the durations of
    /// the lines of an EMOM done in turn (#743); <paramref name="blockRounds"/> are the rounds of the blocks, and
    /// <paramref name="blocks"/> the block of each line, of a part made of blocks (#744).
    /// </summary>
    internal void ListMovements(IEnumerable<(Guid MovementId, IReadOnlyList<(int? Reps, IReadOnlyList<(QuantityUnit Unit, decimal Value, bool Pair)> Quantities, bool Warmup, int? RestSeconds)> Sets)> lines, int buyIn = 0, IReadOnlyList<int?>? intervals = null, short[]? blockRounds = null, IReadOnlyList<int>? blocks = null)
    {
        BlockRounds = blockRounds;
        Movements = [.. lines.SelectMany((line, i) => line.Sets.Select((set, s) => new PartMovement(i, s, line.MovementId, set.Reps, set.Quantities, set.RestSeconds, set.Warmup, i < buyIn, intervals?[i], blockRounds is null ? 0 : blocks![i])))];
    }
}

/// <summary>A block of a part (ADR 0053): its lines, each as its sets in order, done for a number of rounds.</summary>
public sealed record PartBlock(int Rounds, IReadOnlyList<IReadOnlyList<PartMovement>> Lines);

/// <summary>
/// One set of a movement line of a part (#60, #91, #138, ADR 0015): a catalogue movement, its optional reps and
/// quantities. The sets of a line share its <see cref="Position"/> and movement; the same movement can also be on
/// several lines.
/// </summary>
public sealed class PartMovement
{
    public const int MaxPerPart = 15;

    /// <summary>The most sets a line takes (#138).</summary>
    public const int MaxSets = 20;

    /// <summary>The most reps a line takes (#91).</summary>
    public const int MaxReps = 999;

    private PartMovement()
    {
    }

    internal PartMovement(int position, int setPosition, Guid movementId, int? reps, IEnumerable<(QuantityUnit Unit, decimal Value, bool Pair)> quantities, int? restSeconds = null, bool isWarmup = false, bool isBuyIn = false, int? intervalSeconds = null, int block = 0)
    {
        Block = (short)block;
        IsWarmup = isWarmup;
        IntervalSeconds = (short?)intervalSeconds;
        IsBuyIn = isBuyIn;
        RestSeconds = (short?)restSeconds;
        Id = Guid.CreateVersion7();
        Position = (short)position;
        SetPosition = (short)setPosition;
        MovementId = movementId;
        Reps = (short?)reps;
        Quantities = [.. quantities.Select(q => new LineQuantity(q.Unit, q.Value, q.Pair))];
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid PartId { get; private set; }

    /// <summary>The line, 0 to 14, in the athlete's order.</summary>
    public short Position { get; private set; }

    /// <summary>The set within the line, 0 to 19, unique within the part and line (#138).</summary>
    public short SetPosition { get; private set; }

    public Guid MovementId { get; private set; }

    /// <summary>A warm-up set counts nothing in the muscle map (ADR 0020).</summary>
    public bool IsWarmup { get; private set; }

    /// <summary>
    /// The line is in the buy-in of an AMRAP (#750, ADR 0053): done once before the rounds, it counts nothing in the score.
    /// The lines of a buy-in come before those of a round.
    /// </summary>
    public bool IsBuyIn { get; private set; }

    /// <summary>
    /// How long the movement lasts in an EMOM whose movements are done in turn (#743, ADR 0053), the same on every set of the
    /// line: 10 to 600 seconds. Null on an EMOM whose lines are what is done in each interval, on a rest and on other types.
    /// </summary>
    public short? IntervalSeconds { get; private set; }

    /// <summary>The block of the line, from 0, in a part made of blocks (<see cref="SessionPart.BlockRounds"/>); 0 in any other.</summary>
    public short Block { get; private set; }

    /// <summary>The shortest and longest a movement of an EMOM lasts: those of its interval (#33).</summary>
    public const int MinIntervalSeconds = 10;

    public const int MaxIntervalSeconds = 600;

    /// <summary>1 to 999, or null when not given (#91).</summary>
    public short? Reps { get; private set; }

    /// <summary>Fewer reps, before a run (#909).</summary>
    internal void Lessen(int reps) => Reps = (short)reps;

    /// <summary>The athlete chose not to add this set of a Renfo as a record from « PR trouvés » (#873, ADR 0060).</summary>
    public bool PrDeclined { get; private set; }

    public void DeclinePr() => PrDeclined = true;

    /// <summary>The length of this set of a rest line, 5 to 1800 seconds, when given (#95, #561); null on any other line.</summary>
    public short? RestSeconds { get; private set; }

    /// <summary>The shortest and longest rest a line takes: 0:05 to 30:00 (#95).</summary>
    public const int MinRestSeconds = 5;

    public const int MaxRestSeconds = 1800;

    /// <summary>The quantities of the line, at most one per unit (#92), in no particular order.</summary>
    public List<LineQuantity> Quantities { get; private set; } = [];

    /// <summary>The quantities in the order of <see cref="Quantity.Units"/>.</summary>
    public IEnumerable<LineQuantity> OrderedQuantities() => Quantities.OrderBy(q => q.Unit);

    /// <summary>The movement, when loaded with the part.</summary>
    public Movement? Movement { get; private set; }

    /// <summary>The units a set counts in a score instead of its reps (#520), in the order one is picked.</summary>
    private static readonly QuantityUnit[] CountedUnits = [QuantityUnit.Cal, QuantityUnit.M, QuantityUnit.Second, QuantityUnit.Minute];

    /// <summary>
    /// What one set counts in a score (#520, #521; owner, 2026-12-16): its calories, metres or seconds when it is in
    /// one of those units, minutes counted as seconds, rounded down to a whole number; else its reps; else 0, as a rest
    /// line. A kg, cm or cal/h quantity counts nothing. The migration <c>EmomSumOfSets</c> holds the same rule in SQL.
    /// </summary>
    public static int Count(int? reps, IEnumerable<(QuantityUnit Unit, decimal Value)> quantities) =>
        Counted(quantities) is { } quantity
            ? (int)decimal.Floor(quantity.Unit == QuantityUnit.Minute ? quantity.Value * 60 : quantity.Value)
            : reps ?? 0;

    /// <summary>
    /// The unit a set is counted in (#521): that of the quantity <see cref="Count"/> takes, seconds for minutes; null
    /// when it counts its reps.
    /// </summary>
    public static QuantityUnit? CountedUnit(IEnumerable<(QuantityUnit Unit, decimal Value)> quantities) =>
        Counted(quantities)?.Unit is { } unit ? (unit == QuantityUnit.Minute ? QuantityUnit.Second : unit) : null;

    private static (QuantityUnit Unit, decimal Value)? Counted(IEnumerable<(QuantityUnit Unit, decimal Value)> quantities)
    {
        var given = quantities.ToList();
        foreach (var unit in CountedUnits)
        {
            if (given.FirstOrDefault(q => q.Unit == unit) is { Value: > 0 } quantity)
            {
                return quantity;
            }
        }

        return null;
    }
}

/// <summary>A unit and a value on a movement line (#92, ADR 0015): "25 kg", "500 m", "15 cal".</summary>
public sealed class LineQuantity
{
    private LineQuantity()
    {
    }

    internal LineQuantity(QuantityUnit unit, decimal value, bool pair)
    {
        Id = Guid.CreateVersion7();
        Unit = unit;
        Value = value;
        Pair = pair && unit == QuantityUnit.Kg;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid LineId { get; private set; }

    public QuantityUnit Unit { get; private set; }

    /// <summary>Greater than 0, up to 2 decimals, at most <see cref="Quantity.Max"/>; for a pair, the load of one bell.</summary>
    public decimal Value { get; private set; }

    /// <summary>A lighter load or a smaller count, before a run (#909).</summary>
    internal void Lessen(decimal value) => Value = value;

    /// <summary>One dumbbell or kettlebell in each hand (#93); only on a kg quantity.</summary>
    public bool Pair { get; private set; }
}

/// <summary>A part with a description only (#26).</summary>
public sealed class FreeFormPart : SessionPart
{
    private FreeFormPart()
    {
    }

    public FreeFormPart(string description)
        : base(description)
    {
    }
}

/// <summary>
/// Renfo (#96): accessory and strengthening work, with the count of #101 for its rounds, a workout text or movement
/// lines. It has no score.
/// </summary>
public sealed class AccessoryPart : SessionPart
{
    private AccessoryPart()
    {
    }

    public AccessoryPart(string? description)
        : base(description)
    {
    }
}

/// <summary>
/// A rest between two parts (#747, ADR 0053): a duration and nothing else, with no text, movement, score or count. A session
/// has at least one part that is not a rest.
/// </summary>
public sealed class RestPart : SessionPart
{
    private RestPart()
    {
    }

    public RestPart(int restSeconds)
        : base(null)
    {
        RestSeconds = (short)restSeconds;
    }

    /// <summary>How long it lasts, in the bounds of a rest line: 0:05 to 30:00.</summary>
    public short RestSeconds { get; private set; }
}

/// <summary>
/// As many rounds as possible in a duration (#31). The score is rounds plus extra reps, at least one above 0; the extra
/// reps are those of the last round, entered movement by movement (#521) when the part has lines that count. A part of a
/// plan has no score yet: both are null (ADR 0049).
/// </summary>
public sealed class AmrapPart : SessionPart
{
    private AmrapPart()
    {
    }

    /// <summary>
    /// With <paramref name="lastRoundReps"/>, the extra reps are their sum and <paramref name="extraReps"/> is not read.
    /// Without <paramref name="rounds"/> the part has no score: the extra reps and the last round are not read either.
    /// </summary>
    public AmrapPart(string? description, int durationSeconds, int? rounds, int? extraReps, IReadOnlyList<int>? lastRoundReps = null)
        : base(description)
    {
        DurationSeconds = durationSeconds;
        Rounds = rounds;
        LastRoundReps = rounds is null || lastRoundReps is null ? null : [.. lastRoundReps];
        ExtraReps = rounds is null ? null : lastRoundReps?.Sum() ?? extraReps ?? 0;
    }

    public int DurationSeconds { get; private set; }

    /// <summary>A shorter AMRAP, before a run (#909).</summary>
    internal void Shorten(int seconds) => DurationSeconds = seconds;

    /// <summary>The complete rounds; null, with <see cref="ExtraReps"/>, for a part not done yet (ADR 0049).</summary>
    public int? Rounds { get; private set; }

    /// <summary>The reps of the last round; the sum of <see cref="LastRoundReps"/> when there is one.</summary>
    public int? ExtraReps { get; private set; }

    /// <summary>
    /// What was done of each movement line in the last, unfinished round (#521), one entry per line in line order, 0 for
    /// a line without a tile (a rest, or a line that counts nothing). Null when the last round was complete, when the
    /// part has no line that counts, and for a part saved before #521.
    /// </summary>
    public int[]? LastRoundReps { get; private set; }

    /// <summary>Whether the rounds come after a buy-in (#750).</summary>
    public bool HasBuyIn => Movements.Any(m => m.IsBuyIn);

    /// <summary>
    /// The rounds are a single movement in max reps (#750, ADR 0053), told by its line alone: no reps, nothing that counts
    /// and no text that would say them. The score is then a number of reps: a part saved with rounds is not one.
    /// </summary>
    public bool IsMaxReps => Description is null && Rounds is null or 0
        && Movements.Where(m => !m.IsBuyIn).ToList() is [{ RestSeconds: null } only]
        && PartMovement.Count(only.Reps, only.Quantities.Select(q => (q.Unit, q.Value))) == 0;

    public override bool HasScore => Rounds is not null;

    internal override void TakeScore(SessionPart scored)
    {
        var score = (AmrapPart)scored;
        (Rounds, ExtraReps, LastRoundReps) = (score.Rounds, score.ExtraReps, score.LastRoundReps is null ? null : [.. score.LastRoundReps]);
    }
}

/// <summary>How a For Time part ended. Stored as text: <c>finished</c> or <c>capped</c>.</summary>
public enum ForTimeOutcome
{
    Finished,
    Capped,
}

/// <summary>
/// A workout done for time (#32), with an optional cap: either finished in a time (not over the cap), or
/// stopped by the cap with the reps missing to finish (#749, ADR 0053). A part of a plan has no outcome yet (ADR 0049).
/// </summary>
public sealed class ForTimePart : SessionPart
{
    private ForTimePart()
    {
    }

    private ForTimePart(string? description, int? timeCapSeconds, ForTimeOutcome? outcome, int? timeSeconds, int? repsMissing, int? repsAtCap)
        : base(description)
    {
        TimeCapSeconds = timeCapSeconds;
        Outcome = outcome;
        TimeSeconds = timeSeconds;
        RepsMissing = repsMissing;
        RepsAtCap = repsAtCap;
    }

    public int? TimeCapSeconds { get; private set; }

    /// <summary>A shorter cap, before a run (#909).</summary>
    internal void Shorten(int seconds) => TimeCapSeconds = seconds;

    /// <summary>Null for a part not done yet, which has no time and no reps at the cap either (ADR 0049).</summary>
    public ForTimeOutcome? Outcome { get; private set; }

    /// <summary>Only when <see cref="ForTimeOutcome.Finished"/>.</summary>
    public int? TimeSeconds { get; private set; }

    /// <summary>The reps left to do at the cap, 1 or more; when <see cref="ForTimeOutcome.Capped"/>, unless <see cref="RepsAtCap"/> is given.</summary>
    public int? RepsMissing { get; private set; }

    /// <summary>
    /// The reps done at the cap: the meaning of a capped score before ADR 0053, kept by those whose total is not known. Never
    /// with <see cref="RepsMissing"/>, nor compared with it.
    /// </summary>
    public int? RepsAtCap { get; private set; }

    public static ForTimePart Finished(string? description, int? timeCapSeconds, int timeSeconds) =>
        new(description, timeCapSeconds, ForTimeOutcome.Finished, timeSeconds, null, null);

    public static ForTimePart Capped(string? description, int timeCapSeconds, int repsMissing) =>
        new(description, timeCapSeconds, ForTimeOutcome.Capped, null, repsMissing, null);

    /// <summary>A capped score in reps done, as saved, or entered on a page, before ADR 0053.</summary>
    public static ForTimePart CappedWithRepsDone(string? description, int timeCapSeconds, int repsAtCap) =>
        new(description, timeCapSeconds, ForTimeOutcome.Capped, null, null, repsAtCap);

    /// <summary>A part of a plan, whose outcome comes once it is done (ADR 0049).</summary>
    public static ForTimePart Unscored(string? description, int? timeCapSeconds) =>
        new(description, timeCapSeconds, null, null, null, null);

    public override bool HasScore => Outcome is not null;

    internal override void TakeScore(SessionPart scored)
    {
        var score = (ForTimePart)scored;
        (Outcome, TimeSeconds, RepsMissing, RepsAtCap) = (score.Outcome, score.TimeSeconds, score.RepsMissing, score.RepsAtCap);
    }
}

/// <summary>
/// Every minute on the minute (#33): a number of intervals of a fixed length, and its result, one number of reps
/// (#520): by default the sum of the sets of its movement lines.
/// </summary>
public sealed class EmomPart : SessionPart
{
    private EmomPart()
    {
    }

    public EmomPart(string? description, int intervalSeconds, int intervalCount, int? totalReps)
        : base(description)
    {
        IntervalSeconds = intervalSeconds;
        IntervalCount = intervalCount;
        TotalReps = totalReps;
    }

    public int IntervalSeconds { get; private set; }

    public int IntervalCount { get; private set; }

    /// <summary>Fewer intervals, before a run (#909).</summary>
    internal void Shorten(int intervals) => IntervalCount = intervals;

    /// <summary>
    /// The result, the reps of all the intervals added up, 1 to 99 999 (#490, #520). Null on a part of a plan (ADR 0049),
    /// and on an EMOM saved before #520 whose sets add up to 0: it has no score.
    /// </summary>
    public int? TotalReps { get; private set; }

    public int TotalSeconds => IntervalSeconds * IntervalCount;

    /// <summary>The movements follow one another, each for its duration, and start again until the total is reached (#743).</summary>
    public bool InTurn => Movements.Any(m => m.IntervalSeconds is not null);

    /// <summary>The durations are said only when one of them is not a minute (ADR 0053).</summary>
    public bool ShowsIntervals => Movements.Any(m => m.IntervalSeconds is not (null or 60));

    public override bool HasScore => TotalReps is not null;

    internal override void TakeScore(SessionPart scored) => TotalReps = ((EmomPart)scored).TotalReps;
}

/// <summary>
/// Strength work (#43): one lift and 1 to 20 sets of reps and load, with an optional note. It has no workout text.
/// A heavier set becomes a rep-max record by itself, a failed one never does (ADR 0045).
/// </summary>
public sealed class StrengthPart : SessionPart
{
    public const int NoteMaxLength = 300;
    public const int MaxSets = 20;

    private StrengthPart()
    {
    }

    /// <summary>
    /// A Force part (#43, #103, ADR 0017): its sets in order, each naming its lift (the caller checks the lift flag,
    /// ADR 0013), a required cap and an optional note.
    /// </summary>
    public StrengthPart(IEnumerable<(Guid LiftId, int Reps, decimal LoadKg)> sets, int capSeconds, string? note, IReadOnlySet<int>? warmupSets = null, IReadOnlySet<int>? failedSets = null, bool firstPrSearch = false, IReadOnlyDictionary<int, int>? repsInReserve = null, IReadOnlyDictionary<int, int>? prescribedPercents = null)
        : base(null)
    {
        FirstPrSearch = firstPrSearch;
        CapSeconds = capSeconds;
        Note = note;
        Sets = [.. sets.Select((set, i) => new StrengthSet(i, set.LiftId, set.Reps, set.LoadKg, warmupSets?.Contains(i) == true, failedSets?.Contains(i) == true, repsInReserve?.GetValueOrDefault(i, -1) is >= 0 and var reserve ? (short)Math.Min(reserve, Chalker.Domain.FirstPrSearch.MaxReserve) : null, prescribedPercents?.GetValueOrDefault(i, 0) is >= StrengthSet.MinPercent and var percent ? (short)Math.Min(percent, StrengthSet.MaxPercent) : null))];
    }

    /// <summary>
    /// The part is the search for a first max of a strength lift, set by the PR session page (#571, ADR 0045): the run asks
    /// the reps in reserve after each set of 3 and adds the next one. Only a Force part has it.
    /// </summary>
    public bool FirstPrSearch { get; private set; }

    /// <summary>The time cap of the block, 0:01 to 120:00 (#103).</summary>
    public int? CapSeconds { get; private set; }

    public string? Note { get; private set; }

    /// <summary>The sets, in no particular order: sort by <see cref="StrengthSet.Position"/>.</summary>
    public List<StrengthSet> Sets { get; private set; } = [];

    /// <summary>The lifts of the part, in the order of their first set (ADR 0017).</summary>
    public IReadOnlyList<Guid> LiftIds() => [.. Sets.OrderBy(s => s.Position).Select(s => s.MovementId).Distinct()];

    /// <summary>The sets of one lift, in order.</summary>
    public IReadOnlyList<StrengthSet> SetsOf(Guid liftId) => [.. Sets.Where(s => s.MovementId == liftId).OrderBy(s => s.Position)];

    /// <summary>The score (#103): the heaviest load of each lift, in the order of the lifts. A failed set is not lifted (#570).</summary>
    public IReadOnlyList<(Guid LiftId, decimal LoadKg)> Heaviest() => [.. LiftIds().Select(id => (id, SetsOf(id).Where(s => !s.Failed).Select(s => s.LoadKg).DefaultIfEmpty().Max()))];

    /// <summary>
    /// Consecutive identical sets grouped, in order: 5 @ 80, 5 @ 80, 3 @ 90 gives (2, 5, 80), (1, 3, 90). Warm-up sets
    /// group apart; with <paramref name="withWarmups"/> false the flag is ignored and always false. Failed sets group apart too (#570),
    /// and so do sets prescribed at another % of 1RM (#745).
    /// </summary>
    public IReadOnlyList<(int Count, int Reps, decimal LoadKg, bool Warmup, bool Failed, int? Percent)> GroupedSets(Guid liftId, bool withWarmups = true)
    {
        var groups = new List<(int Count, int Reps, decimal LoadKg, bool Warmup, bool Failed, int? Percent)>();
        foreach (var set in SetsOf(liftId))
        {
            var warmup = withWarmups && set.IsWarmup;
            if (groups.Count > 0 && groups[^1].Reps == set.Reps && groups[^1].LoadKg == set.LoadKg && groups[^1].Warmup == warmup && groups[^1].Failed == set.Failed && groups[^1].Percent == set.PrescribedPercent)
            {
                groups[^1] = (groups[^1].Count + 1, set.Reps, set.LoadKg, warmup, set.Failed, set.PrescribedPercent);
            }
            else
            {
                groups.Add((1, set.Reps, set.LoadKg, warmup, set.Failed, set.PrescribedPercent));
            }
        }

        return groups;
    }
}

/// <summary>One set of a Strength part (#43): reps from 1 to 100 and a load from 0 to 500 kg.</summary>
public sealed class StrengthSet
{
    public const int MaxReps = 100;

    /// <summary>The prescribed % of 1RM goes from 1 to 150 (ADR 0053).</summary>
    public const int MinPercent = 1;

    public const int MaxPercent = 150;

    private StrengthSet()
    {
    }

    internal StrengthSet(int position, Guid movementId, int reps, decimal loadKg, bool isWarmup = false, bool failed = false, short? repsInReserve = null, short? prescribedPercent = null)
    {
        PrescribedPercent = prescribedPercent;
        RepsInReserve = repsInReserve;
        IsWarmup = isWarmup;
        Failed = failed;
        Id = Guid.CreateVersion7();
        Position = (short)position;
        MovementId = movementId;
        Reps = (short)reps;
        LoadKg = loadKg;
    }

    public Guid Id { get; private set; }

    /// <summary>Set by the data layer on insert, from the signed-in athlete (ADR 0005).</summary>
    public Guid AthleteId { get; private set; }

    public Guid PartId { get; private set; }

    /// <summary>A warm-up set counts nothing in the muscle map (ADR 0020).</summary>
    public bool IsWarmup { get; private set; }

    /// <summary>0 to 19, unique within the part.</summary>
    public short Position { get; private set; }

    /// <summary>The lift of the set (#103, ADR 0017).</summary>
    public Guid MovementId { get; private set; }

    /// <summary>The lift, when loaded with the set.</summary>
    public Movement? Lift { get; private set; }

    public short Reps { get; private set; }

    public decimal LoadKg { get; private set; }

    /// <summary>A lighter load, before a run (#909).</summary>
    internal void Lighten(decimal loadKg) => LoadKg = loadKg;

    /// <summary>The athlete chose not to add this set as a record from « PR trouvés » (#545, ADR 0045).</summary>
    public bool PrDeclined { get; private set; }

    public void DeclinePr() => PrDeclined = true;

    /// <summary>
    /// The athlete could not lift it, said in the run (#570, ADR 0045). A failed set keeps its load and reps as planned,
    /// never becomes a record and has no effort pill; it counts in the muscle load, the effort having been made.
    /// </summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// The reps the athlete said they could still have done after a set of the first-PR search (#571), 0 to 5, 5 meaning
    /// 5 or more; null for any other set.
    /// </summary>
    public short? RepsInReserve { get; private set; }

    /// <summary>
    /// The % of 1RM the set was prescribed at, 1 to 150 (#745, ADR 0053): kept as prescribed, while <see cref="LoadKg"/> is
    /// the load worked out then and corrected by the athlete, and the only one judged and recorded as a PR. Null for a set entered by its load.
    /// </summary>
    public short? PrescribedPercent { get; private set; }
}

/// <summary>The type an athlete picks for a part, as the form sends it.</summary>
public enum PartType
{
    FreeForm,
    Amrap,
    ForTime,
    Emom,
    Strength,
    Accessory,
    Rest,
}
