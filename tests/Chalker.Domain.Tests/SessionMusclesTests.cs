namespace Chalker.Domain.Tests;

// #61, ADR 0020: the muscles a session worked.
public class SessionMusclesTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly string[] Names = ["Clean", "Strict press", "Back squat", "Pull-up", "Air squat", "Rest"];
    private static readonly Dictionary<Guid, SeedMovement> Movements = Names.ToDictionary(_ => Guid.NewGuid(), n => Catalogue.Find(Movement.KeyOf(n))!);
    private static readonly DateOnly Today = new(2026, 12, 12);

    [Fact]
    public void Four_hard_sets_give_their_principal_muscle_four_points()
    {
        var levels = Of([Force(("Strict press", 4))])!;

        Assert.Empty(levels.Principal);
        Assert.Equal(["delts"], levels.Secondary);
        Assert.Equal(["abs", "triceps"], levels.Support);
    }

    [Fact]
    public void A_muscle_reaches_principal_at_five_and_a_support_muscle_counts_nothing()
    {
        var levels = Of([Force(("Clean", 4), ("Strict press", 4))])!;

        // Delts: 4 from the presses, 2 from the cleans.
        Assert.Equal(["delts"], levels.Principal);
        Assert.Equal(["glutes"], levels.Secondary);
        Assert.Equal(["quads", "hamstrings", "erectors", "abs", "traps", "triceps"], levels.Support);
    }

    [Fact]
    public void An_easy_set_counts_for_less()
    {
        var levels = Of([Force(("Clean", 4))], effort: 0.25m)!;

        Assert.Equal(["glutes"], levels.Support);
        Assert.Empty(levels.Principal.Concat(levels.Secondary));
    }

    [Fact]
    public void Times_multiplies_the_sets()
    {
        var levels = Of([Force(times: "2", ("Strict press", 3))])!;

        Assert.Equal(["delts"], levels.Principal);
    }

    [Fact]
    public void The_work_of_the_movements_adds_up_to_the_scores_of_the_session()
    {
        // #400: the muscle review lists, per muscle, the movements that gave its score.
        SessionPart[] parts = [Force(("Clean", 4), ("Strict press", 4)), Amrap("20", "Pull-up", "Air squat", "Rest")];

        var work = SessionMuscles.Work(parts, id => Movements[id].Muscles, id => Movements[id].IsRest, (_, _, _) => 1);
        var scores = SessionMuscles.Scores(parts, id => Movements[id].Muscles, id => Movements[id].IsRest, (_, _, _) => 1);

        Assert.Equal(
            scores.OrderBy(s => s.Key, StringComparer.Ordinal),
            work.SelectMany(w => w.Scores).GroupBy(s => s.Key).Select(g => KeyValuePair.Create(g.Key, g.Sum(s => s.Value))).OrderBy(s => s.Key, StringComparer.Ordinal));
        Assert.Equal(4, work.Single(w => w.MovementId == Id("Strict press")).Scores["delts"]);
        Assert.Equal(2, work.Single(w => w.MovementId == Id("Clean")).Scores["delts"]);
        Assert.DoesNotContain(work, w => w.MovementId == Id("Rest"));
    }

    [Fact]
    public void A_wod_counts_a_set_per_two_minutes_shared_between_its_movements()
    {
        // 20 minutes make 10 sets, 5 for each movement.
        var levels = Of([Amrap("20", "Pull-up", "Air squat", "Rest")])!;

        Assert.Equal(["quads", "lats", "biceps"], levels.Principal);
    }

    [Fact]
    public void A_warm_up_part_or_set_counts_nothing()
    {
        Assert.Null(Of([Renfo("Air squat", warmup: true)]));
        Assert.NotNull(Of([Renfo("Air squat", warmup: false)]));

        var part = Part(new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [Id("Strict press")],
            Sets: [new SetFields("5", "40", Warmup: true), new SetFields("5", "40")]));

        Assert.Equal(["delts"], Of([part])!.Support);
    }

    // ADR 0028: a WOD cannot be a warm-up; a flag it kept from before counts for nothing.
    [Fact]
    public void A_flagged_wod_counts_in_full()
    {
        var levels = Of([Amrap("20", ["Air squat"], warmup: true)])!;

        Assert.Equal(["quads", "glutes"], levels.Principal);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 0.5)]
    [InlineData(10, 0.5)]
    [InlineData(11, 0.25)]
    public void The_effort_factor_comes_from_the_reserve(int? reserve, double factor) =>
        Assert.Equal((decimal)factor, SetEffort.Factor(reserve));

    private static MuscleLevels? Of(IEnumerable<SessionPart> parts, decimal effort = 1) => SessionMuscles.Of(
        parts, id => Movements[id].Muscles, id => Movements[id].IsRest, (_, _, _) => effort);

    private static Guid Id(string name) => Movements.Single(m => m.Value.Name == name).Key;

    private static SessionPart Part(PartFields fields) => Assert.Single(SessionInput.Validate(Today.ToDateTime(TimeOnly.MinValue), null, [fields], Today.ToDateTime(TimeOnly.MinValue)).Value!.Parts);

    private static SessionPart Force(params (string Lift, int Sets)[] lifts) => Force("1", lifts);

    private static SessionPart Force(string times, params (string Lift, int Sets)[] lifts) => Part(new PartFields(PartType.Strength, null, CapMinutes: "10",
        Lifts: [.. lifts.Select(l => (Guid?)Id(l.Lift))],
        Sets: [.. lifts.SelectMany((l, i) => Enumerable.Repeat(new SetFields("5", "40", i), l.Sets))],
        Times: times));

    private static SessionPart Renfo(string movement, bool warmup) => Part(new PartFields(PartType.Accessory, null,
        Movements: [.. Enumerable.Repeat(new LineFields(Id(movement), Reps: "10"), 5)], Warmup: warmup));

    private static SessionPart Amrap(string minutes, params string[] movements) => Amrap(minutes, movements, warmup: false);

    private static SessionPart Amrap(string minutes, string[] movements, bool warmup) => Part(new PartFields(PartType.Amrap, null, DurationMinutes: minutes,
        Rounds: "1", ExtraReps: "0", Movements: [.. movements.Select(m => new LineFields(Id(m), IsRest: m == "Rest", Reps: m == "Rest" ? "1:00" : "10"))],
        Warmup: warmup));
}
