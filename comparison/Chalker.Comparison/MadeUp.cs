using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Chalker.Domain;

namespace Chalker.Comparison;

/// <summary>
/// Made-up data to build cases with; nothing in it comes from an athlete. The tests of the app have the same movements,
/// catalogues and ready-made sessions (app/tests/comparison/made-up.ts). A subject that needs more builds it in its own
/// file: this one is shared by every subject, so a port never changes it.
/// </summary>
internal static class MadeUp
{
    /// <summary>When everything made up was created, unless a case says otherwise.</summary>
    public static readonly DateTimeOffset Created = new(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);

    /// <summary>The catalogues of the site, from <c>seed/</c>. The tests of the app have them too: leave them out of the input.</summary>
    public static readonly MovementCatalogue Movements = MovementCatalogue.Parse(Seed("movements"));

    public static readonly SkillCatalogue Skills = SkillCatalogue.Parse(Seed("skills"), Movements);

    public static readonly BenchmarkCatalogue Benchmarks = BenchmarkCatalogue.Parse(Seed("benchmarks"), Movements);

    public static readonly PlaceCatalogue Places = PlaceCatalogue.Parse(Seed("places"));

    private static readonly HashSet<Guid> Named = [];

    private static readonly Dictionary<Guid, Movement> Known = [];

    /// <summary>
    /// The movements that the tests of the app know by their id: every one of the seed, one of them first added by an
    /// athlete (Kip swing), and one that the seed does not hold (Zercher carry).
    /// </summary>
    public static readonly IReadOnlyList<Movement> AllMovements = [.. Movements.All.Select(m => m.Name).Append(AddedByAnAthlete).Select(OfSeed)];

    private const string AddedByAnAthlete = "Zercher carry";

    private const string CompletedByTheSeed = "Kip swing";

    /// <summary>
    /// A movement, by its name in the seed; any other name makes a movement that only the case knows. Its id comes from
    /// its name, so it is the same in every case and every run, and rules that order by id can be compared.
    /// </summary>
    public static Movement Movement(string name, bool isLift = false)
    {
        if (Known.TryGetValue(IdOf(name), out var known))
        {
            return known;
        }

        return Keep(Domain.Movement.Seeded(name, isLift, Created));
    }

    public static Movement Lift(string name) =>
        Movement(name, isLift: true) is { IsLift: true } lift ? lift : throw new InvalidOperationException($"{name} is not a lift.");

    /// <summary>
    /// An id that stays the same in every run and is written as it is. The others are random, so a rule that orders by
    /// them has no stable result: give it these.
    /// </summary>
    public static Guid Id(string name)
    {
        var id = IdOf(name);
        Named.Add(id);
        return id;
    }

    /// <summary>Gives a session, a record or a part the id of a name (<see cref="Id"/>).</summary>
    public static T WithId<T>(T entity, string name)
        where T : class
    {
        Assign(entity, "Id", Id(name));
        return entity;
    }

    public static bool IsNamed(Guid id) => Named.Contains(id);

    public static RepMaxRecord Record(Movement lift, int reps, decimal loadKg, DateOnly on, DateTimeOffset? created = null) =>
        RepMaxRecord.Create(lift.Id, new(reps, loadKg, on, null), created ?? Created);

    /// <summary>
    /// A session done, ready to give to a rule: its parts are written as typed in the form of the site, which checks them,
    /// and the app reads the result, so a rule is ported without the form. Its movements are loaded, as on the site.
    /// </summary>
    public static Session Session(DateTime at, params PartFields[] parts) => Create(at, parts, planned: false);

    /// <summary>A planned session: its parts have no score.</summary>
    public static Session Plan(DateTime at, params PartFields[] parts) => Create(at, parts, planned: true);

    /// <summary>A line of a part, by the name of its movement: <c>Line("Row erg", null, ("cal", "15"))</c>.</summary>
    public static LineFields Line(string movement, string? reps, params (string Unit, string Value)[] quantities) =>
        new(Movement(movement).Id, reps, Quantities(quantities));

    /// <summary>A further set of a line.</summary>
    public static LineSetFields Set(string? reps, params (string Unit, string Value)[] quantities) => new(reps, Quantities(quantities));

    /// <summary>A rest line, with the duration of each of its sets.</summary>
    public static LineFields RestLine(params string[] durations) =>
        new(Movement("Rest").Id, durations[0], IsRest: true, MoreSets: [.. durations.Skip(1).Select(d => new LineSetFields(d))]);

    /// <summary>A Force part of one lift.</summary>
    public static PartFields Force(string lift, params (string Reps, string Load)[] sets) =>
        new(PartType.Strength, null, CapMinutes: "20", Lifts: [Lift(lift).Id], Sets: [.. sets.Select(s => new SetFields(s.Reps, s.Load))]);

    public static PartFields Renfo(string times, params LineFields[] lines) => new(PartType.Accessory, null, Times: times, Movements: lines);

    /// <summary>An AMRAP with its score; without one for a plan, as <paramref name="rounds"/> null.</summary>
    public static PartFields Amrap(string minutes, string? rounds, string? extraReps, params LineFields[] lines) =>
        new(PartType.Amrap, null, DurationMinutes: minutes, Rounds: rounds, ExtraReps: extraReps, TotalRound: true, Movements: lines);

    /// <summary>A For Time finished in a time, "11:42"; without a score for a plan, as <paramref name="time"/> null.</summary>
    public static PartFields ForTime(string? capMinutes, string? time, params LineFields[] lines) =>
        new(PartType.ForTime, null, CapMinutes: capMinutes, Outcome: time is null ? null : ForTimeOutcome.Finished,
            TimeMinutes: time?.Split(':')[0], TimeSeconds: time?.Split(':')[1], Movements: lines);

    public static PartFields Emom(string intervalSeconds, string intervals, string? totalReps, params LineFields[] lines) =>
        new(PartType.Emom, null, IntervalSeconds: intervalSeconds, IntervalCount: intervals, TotalReps: totalReps, Movements: lines);

    public static PartFields Rest(string duration) => new(PartType.Rest, null, Rest: duration);

    public static PartFields FreeForm(string text) => new(PartType.FreeForm, text);

    /// <summary>
    /// Ready-made sessions, by name, that go through every type of part and every form it takes. They are made again each
    /// time, as a rule may change them. The tests of the app have them too, by the same names.
    /// </summary>
    public static IReadOnlyList<(string Name, Session Session)> Sessions()
    {
        var evening = new DateTime(2026, 12, 10, 18, 30, 0);
        var rated = Session(evening.AddDays(-7), Force("Deadlift", ("5", "100"), ("5", "110,5")));
        rated.Rate(7, Created);
        rated.TypeDuration(3900, Created);
        var run = Session(evening.AddDays(-6), FreeForm("Footing\n30 minutes"));
        run.TimeRun(1834, Created);

        var lifted = Plan(evening.AddDays(2), Force("Back squat", ("5", "60"), ("3", "80"), ("3", "102,5")) with { Sets = Warmed(("5", "60"), ("3", "80"), ("3", "102,5")) }, Renfo("4", Line("Pendlay row", "12", ("kg", "50"))));
        lifted.PlanForLifts([Lift("Back squat").Id], "mvp-floor");
        var renfo = Plan(evening.AddDays(1), Superset());
        renfo.PlanFor([Skills.Get("ring-row"), Skills.Get("push-up")], "mvp-mezzanine");

        var completed = Plan(evening, Superset(), Holds());
        completed.PlanFor([Skills.Get("ring-row")], "mvp-floor");
        SessionRun.Finish(completed, SessionRun.Steps(completed).Select((step, i) => (step, i))
            .Where(s => s.step.Kind != RunStepKind.Rest).ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg, s.step.Seconds)), evening, new(evening, TimeSpan.Zero));

        var fran = Session(evening.AddDays(-5), ForTime("12", "5:12", Rounds("Thruster", "43"), Rounds("Pull-up", null)));
        fran.MarkPart(0, Benchmarks.Find("fran"), BenchmarkLevel.Rx, Created);

        // The database gives the parts, the lines and the sets in any order.
        var shuffled = Session(evening.AddDays(-9), Superset(), Renfo("1", Line("DB Row", "12", ("kg", "22,5")) with { MoreSets = [Set("10", ("kg", "25")), Set("8", ("kg", "27,5"))] }), Mixed(), Force("Clean", ("3", "60"), ("2", "70"), ("1", "80")));
        shuffled.Parts.Reverse();
        foreach (var part in shuffled.Parts)
        {
            part.Movements.Reverse();
            part.Movements.ForEach(m => m.Quantities.Reverse());
            (part as StrengthPart)?.Sets.Reverse();
        }

        (string, Session)[] sessions =
        [
            ("Every type of part", Session(evening,
                FreeForm("Mobilité, 10 minutes"),
                Mixed(),
                Rest("3:00"),
                Amrap("12", "4", "7", Line("Pull-up", "10"), Line("Row erg", null, ("cal", "12,5"))) with { Description = "Au tableau" },
                ForTime("15", "11:42", Line("Wall ball", "20", ("kg", "9")), Line("Run", null, ("m", "400"))) with { Times = "2" },
                Emom("60", "10", "50", Line("Burpee", "5")),
                Superset())),
            ("An AMRAP after a buy-in", Session(evening, Amrap("10", "3", "0", Line("Run", null, ("m", "800")) with { BuyIn = true }, Line("Box jump", "10", ("cm", "60")), Line("Push-up", "15")))),
            ("An AMRAP of a movement in max reps", Session(evening, Amrap("8", "0", "41", Line("Row erg", null, ("cal", "30")) with { BuyIn = true }, Line("Burpee", null)))),
            ("An AMRAP with its last round by movement", Session(evening, new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: "5", FullRound: false, Movements:
                [Line("Pull-up", "5") with { LastRound = "5" }, Line("Push-up", "10") with { LastRound = "4" }, Line("Air squat", "15") with { LastRound = "0" }]))),
            ("A For Time in blocks", Session(evening, ForTime("20", "17:03", Line("Deadlift", "10", ("kg", "80")) with { Block = 0 }, Line("Box jump", "12", ("cm", "50")) with { Block = 0 }, RestLine("1:00") with { Block = 0 }, Line("Thruster", "8", ("kg", "40")) with { Block = 1 }) with { BlockRounds = ["3", "2"] })),
            ("A For Time stopped by its cap", Session(evening, ForTime("9", null, Line("Snatch", "30", ("kg", "50"))) with { Outcome = ForTimeOutcome.Capped, RepsMissing = "6" })),
            ("A For Time stopped by its cap, in reps done", Session(evening, ForTime("9", null, Line("Snatch", "30", ("kg", "50"))) with { Outcome = ForTimeOutcome.Capped, RepsAtCap = "143" })),
            ("A For Time in words, without a cap", Session(evening, ForTime(null, "42:05") with { Description = "5 km" })),
            ("An EMOM in turn", Session(evening, Emom("60", "12", "96", Line("Burpee", "8") with { Interval = "0:30" }, Line("Push-up", "10") with { Interval = "0:30" }, Line("Row erg", null, ("cal", "12")) with { Interval = "2:00" }, RestLine("1:00") with { Interval = "1:00" }))),
            ("An EMOM in turn, a minute each", Session(evening, Emom("60", "10", "70", Line("Push-up", "12") with { Interval = "1:00" }, Line("Plank", null, ("s", "30")) with { Interval = "1:00" }))),
            ("An attempt of a benchmark", fran),
            ("Warm-up parts", Session(evening, Renfo("2", Line("Ring row", "10"), Line("Row erg", null, ("min", "2"))) with { Warmup = true }, Force("Bench press", ("10", "20"), ("5", "40")) with { Warmup = true })),
            ("A search of a first max", Session(evening, new PartFields(PartType.Strength, "", CapMinutes: "20", Lifts: [Lift("Front squat").Id], Note: "Barre à vide", FirstPrSearch: true,
                Sets: [new("10", "20", Warmup: true), new("3", "30", RepsInReserve: 5), new("3", "40", RepsInReserve: 3), new("3", "45", RepsInReserve: 1)]))),
            ("A Renfo by sets, with its rests", Session(evening, Renfo("1",
                Line("DB Row", "12", ("kg", "22,5")) with { MoreSets = [Set("12", ("kg", "22,5")), Set("10", ("kg", "25"))] }, RestLine("1:00", "1:30", "2:00"),
                Line("Single-leg box pull-up", "8") with { MoreSets = [Set("8"), Set("6")] }))),
            ("Holds with their load", Session(evening, Holds())),
            ("A Renfo in words", Session(evening, Renfo("3") with { Description = "Gainage au choix" })),
            ("Movements of athletes", Session(evening, Renfo("2", Line(AddedByAnAthlete, null, ("m", "40")), Line(CompletedByTheSeed, "10")))),
            ("Rated, its duration typed", rated),
            ("Its duration from the run", run),
            ("A plan of every WOD", Plan(evening.AddDays(3), Amrap("12", null, null, Line("Pull-up", "10")), Rest("2"), ForTime("15", null, Line("Run", null, ("m", "2000"))), Rest("1:30"), Emom("90", "8", null, Line("Power clean", "3", ("kg", "60"))))),
            ("A Renfo planned for skills", renfo),
            ("A Renfo planned for a lift", lifted),
            ("A plan done", completed),
            ("In any order", shuffled),
        ];
        return [.. sessions.Select(s => (s.Item1, WithId(Loaded(s.Item2), s.Item1)))];
    }

    private static PartFields Mixed() => new(PartType.Strength, null, CapMinutes: "20", Lifts: [Lift("Back squat").Id, Lift("Clean").Id], Note: "Tempo", Times: "2", Sets:
    [
        new("5", "60", Warmup: true), new("5", "60"), new("5", "95"), new("5", "95"), new("3", "105", Failed: true), new("3", "105"),
        new("2", "75", Lift: 1, Percent: "80"), new("2", "75", Lift: 1, Percent: "80"), new("2", "75", Lift: 1), new("1", "82,5", Lift: 1, Failed: true),
    ]);

    /// <summary>Three rounds of two movements, one of them with a bell in each hand, then two rounds of another.</summary>
    private static PartFields Superset() => new(PartType.Accessory, null, BlockRounds: ["3", "2"], Movements:
    [
        new(Movement("DB Bench press").Id, "12", [new("kg", "22,5", Pair: true)], Block: 0),
        new(Movement("Pendlay row").Id, "10", [new("kg", "50")], Block: 0),
        RestLine("1:30") with { Block = 0 },
        new(Movement("Bicep curl").Id, "15", [new("kg", "10", Pair: true)], Block: 1),
    ]);

    private static PartFields Holds() => Renfo("3", new LineFields(Movement("Farmer carry").Id, null, [new("kg", "24", Pair: true)]), RestLine("1:30"), Line("Front rack hold", null, ("kg", "60")), Line("Plank", null, ("s", "45"), ("kg", "10")));

    private static LineFields Rounds(string movement, string? load)
    {
        (string, string)[] quantities = load is null ? [] : [("kg", load)];
        return Line(movement, "21", quantities) with { MoreSets = [Set("15", quantities), Set("9", quantities)] };
    }

    private static SetFields[] Warmed(params (string Reps, string Load)[] sets) => [.. sets.Select((s, i) => new SetFields(s.Reps, s.Load, Warmup: i == 0))];

    private static QuantityFields[] Quantities((string Unit, string Value)[] quantities) => [.. quantities.Select(q => new QuantityFields(q.Unit, q.Value))];

    private static Session Create(DateTime at, PartFields[] parts, bool planned)
    {
        var (valid, errors) = SessionInput.Validate(at, null, parts, now: at, planned);
        if (valid is null)
        {
            throw new InvalidOperationException("The made-up session is refused: " + string.Join(", ", errors));
        }

        // Loaded first: planning a session reads its movements.
        Load(valid.Parts);
        return Domain.Session.Create(valid, new DateTimeOffset(at, TimeSpan.Zero));
    }

    /// <summary>With the movements of the lines that a run added, as when the site reads the session again.</summary>
    private static Session Loaded(Session session)
    {
        Load(session.Parts);
        return session;
    }

    private static void Load(IEnumerable<SessionPart> parts)
    {
        foreach (var part in parts)
        {
            part.Movements.ForEach(line => Assign(line, nameof(PartMovement.Movement), Known[line.MovementId]));
            (part as StrengthPart)?.Sets.ForEach(set => Assign(set, nameof(StrengthSet.Lift), Known[set.MovementId]));
        }
    }

    private static Movement OfSeed(string name)
    {
        if (name is not (AddedByAnAthlete or CompletedByTheSeed))
        {
            return Keep(Domain.Movement.Seeded(name, Movements.Find(Domain.Movement.KeyOf(name))!.IsLift, Created));
        }

        var added = Domain.Movement.AddedBy(Id("The athlete who added a movement"), name, false, Created);
        if (name == CompletedByTheSeed)
        {
            added.Complete(Created.AddDays(30));
        }

        return Keep(added);
    }

    private static Movement Keep(Movement movement)
    {
        // The id first: C# reads the index of an assignment before its right-hand side.
        WithId(movement, movement.Name);
        return Known[movement.Id] = movement;
    }

    private static Guid IdOf(string name) => new(SHA256.HashData(Encoding.UTF8.GetBytes(Domain.Movement.KeyOf(name))).AsSpan(0, 16));

    /// <summary>What the data layer sets, through a setter that is private.</summary>
    private static void Assign(object entity, string property, object? value) =>
        entity.GetType().GetProperty(property)!.DeclaringType!.GetProperty(property)!.SetValue(entity, value);

    private static string Seed(string name) => File.ReadAllText(Path.Combine(Repository.Root, "seed", name + ".json"));
}
