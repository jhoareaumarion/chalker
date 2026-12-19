namespace Chalker.Domain.Tests;

// #750, ADR 0053: an AMRAP that starts with a buy-in, and one of a single movement in max reps.
public class BuyInTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();
    private static readonly Guid PullUp = Guid.NewGuid();

    private static PartFields Amrap(params LineFields[] lines) => new(PartType.Amrap, null, DurationMinutes: "12", Movements: lines);

    private static LineFields Calories(string count) => new(Row, null, [new("cal", count)], BuyIn: true);

    private static AmrapPart Valid(PartFields fields, bool planned = false)
    {
        var (value, errors) = SessionInput.Validate(Now, null, [fields], planned ? Now.AddDays(-1) : Now);
        Assert.Empty(errors);
        return Assert.IsType<AmrapPart>(Assert.Single(value!.Parts));
    }

    private static SessionError[] Refused(PartFields fields) => [.. SessionInput.Validate(Now, null, [fields], Now).Errors.Select(e => e.Code)];

    [Fact]
    public void The_buy_in_comes_first_with_its_figures_and_is_not_in_the_round()
    {
        var part = Valid(Amrap(new(Burpee, "10", LastRound: "4"), Calories("15") with { LastRound = "15" }, new(PullUp, "5"), new(PullUp, "20", [new("kg", "10")], BuyIn: true)) with { Rounds = "5", FullRound = false });

        Assert.True(part.HasBuyIn);
        Assert.Equal([(Row, true), (PullUp, true), (Burpee, false), (PullUp, false)], part.Lines().Select(l => (l[0].MovementId, l[0].IsBuyIn)));
        Assert.Equal((20, 10m), ((int?)part.Lines()[1][0].Reps, part.Lines()[1][0].Quantities.Single().Value));
        Assert.Equal((5, 4), (part.Rounds, part.ExtraReps));
        Assert.Equal([0, 0, 4, 0], part.LastRoundReps!);
        Assert.Equal(15, BenchmarkComparison.RoundReps(part));
        Assert.Equal(79, BenchmarkComparison.TotalReps(part));
    }

    [Fact]
    public void A_total_under_a_round_is_compared_with_the_round_alone()
    {
        var fields = Amrap(Calories("15"), new(Burpee, "10")) with { Rounds = "5", TotalRound = true };

        Assert.Equal(9, Valid(fields with { ExtraReps = "9" }).ExtraReps);
        Assert.Equal([SessionError.LastRoundOverRound], Refused(fields with { ExtraReps = "10" }));
    }

    [Fact]
    public void A_buy_in_alone_is_no_amrap_and_another_type_has_none()
    {
        Assert.NotEmpty(Refused(Amrap(Calories("15")) with { Rounds = "5" }));

        var (value, errors) = SessionInput.Validate(Now, null, [new PartFields(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", TotalReps: "50", Movements: [new(Burpee, "5"), Calories("15")])], Now);
        Assert.Empty(errors);
        Assert.Equal([(Burpee, false), (Row, false)], Assert.Single(value!.Parts).Lines().Select(l => (l[0].MovementId, l[0].IsBuyIn)));
    }

    [Fact]
    public void The_sets_of_a_buy_in_do_not_count_the_rounds()
    {
        LineSetFields[] more = [new("10"), new("10")];

        Assert.Null(SessionInput.RoundCounts((LineFields[])[new(Burpee, "10", MoreSets: more, BuyIn: true), new(PullUp, "5")]).Rounds);
        Assert.Equal(3, SessionInput.RoundCounts((LineFields[])[Calories("15"), new(PullUp, "5", MoreSets: more)]).Rounds);
    }

    [Fact]
    public void A_single_movement_without_reps_is_in_max_reps_and_its_score_is_a_number_of_reps()
    {
        var part = Valid(Amrap(Calories("15"), new(Burpee, null)) with { Rounds = "0", ExtraReps = "87", TotalRound = true });

        Assert.True(part.IsMaxReps);
        Assert.Equal((0, 87), (part.Rounds, part.ExtraReps));
        Assert.True(Valid(Amrap(new LineFields(Burpee, null, [new("kg", "20")]), Calories("15")), planned: true).IsMaxReps);
    }

    [Fact]
    public void Reps_a_second_movement_a_description_or_rounds_make_it_an_ordinary_amrap()
    {
        var fields = Amrap(new LineFields(Burpee, null)) with { Rounds = "0", ExtraReps = "87", TotalRound = true };

        Assert.True(Valid(fields).IsMaxReps);
        Assert.False(Valid(fields with { Movements = [new(Burpee, "10")] }).IsMaxReps);
        Assert.False(Valid(fields with { Movements = [new(Burpee, null), new(PullUp, null)] }).IsMaxReps);
        Assert.False(Valid(fields with { Description = "10 burpees" }).IsMaxReps);
        Assert.False(Valid(fields with { Rounds = "5" }).IsMaxReps);
    }

    [Fact]
    public void A_planned_one_keeps_its_buy_in_through_the_run()
    {
        var plan = SessionRunTests.Plan(Amrap(Calories("15"), new(Burpee, "10")));
        var (score, errors) = SessionInput.Score(plan.Parts[0], new PartFields(null, null, Rounds: "6", FullRound: false, Movements: [new(Guid.Empty, LastRound: ""), new(Guid.Empty, LastRound: "3")]));
        Assert.Empty(errors);

        var results = SessionRun.Steps(plan).Select((step, i) => (step, i)).ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg));
        Assert.True(SessionRun.Finish(plan, results, new DateTime(2026, 12, 5, 18, 5, 0), DateTimeOffset.UnixEpoch, scores: new Dictionary<int, SessionPart> { [0] = score! }));

        var done = Assert.IsType<AmrapPart>(Assert.Single(plan.Parts));
        Assert.Equal((6, 3), (done.Rounds, done.ExtraReps));
        Assert.Equal([true, false], done.Lines().Select(l => l[0].IsBuyIn));
        Assert.Equal([0, 3], done.LastRoundReps!);
    }

    [Fact]
    public void An_amrap_with_a_buy_in_is_not_an_attempt_of_a_benchmark()
    {
        var benchmarks = BenchmarkCatalogue.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "benchmarks.json")), Catalogue);
        var cindy = benchmarks.Find("cindy")!;

        Assert.True(cindy.Fits(Valid(Amrap(new LineFields(Burpee, "10")) with { Rounds = "5" })));
        Assert.False(cindy.Fits(Valid(Amrap(Calories("15"), new(Burpee, "10")) with { Rounds = "5" })));
    }

    [Fact]
    public void The_muscles_of_the_buy_in_and_of_the_max_reps_are_counted()
    {
        var movements = new Dictionary<Guid, SeedMovement> { [PullUp] = Catalogue.Find(Movement.KeyOf("Pull-up"))!, [Burpee] = Catalogue.Find(Movement.KeyOf("Air squat"))! };
        var part = Valid(Amrap(new LineFields(PullUp, "10", BuyIn: true), new(Burpee, null)) with { Rounds = "0", ExtraReps = "87", TotalRound = true });

        var work = SessionMuscles.Work([part], id => movements[id].Muscles, id => movements[id].IsRest, (_, _, _) => 1);

        Assert.Equal([PullUp, Burpee], work.Select(w => w.MovementId));
        Assert.All(work, w => Assert.NotEmpty(w.Scores));
    }
}
