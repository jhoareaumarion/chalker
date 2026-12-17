namespace Chalker.Domain.Tests;

// #571, ADR 0045: the first-PR search of a strength lift, from the reps the athlete had left after each set of 3.
public class FirstPrSearchTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly Guid Bench = Guid.NewGuid();
    private static readonly DateTime Day = new(2026, 12, 10, 18, 0, 0);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(2, 2.5, 2.5)]
    [InlineData(3, 5, 2.5)]
    [InlineData(4, 5, 2.5)]
    [InlineData(5, 10, 5)]
    public void The_next_load_adds_10_5_or_2_point_5_kg_on_a_lower_body_lift_and_5_or_2_point_5_on_an_upper_body_lift(int reserve, double lower, double upper)
    {
        Assert.Equal((decimal)lower, FirstPrSearch.Add(lowerBody: true, reserve));
        Assert.Equal((decimal)upper, FirstPrSearch.Add(lowerBody: false, reserve));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    public void The_search_stops_at_0_or_1_rep_left(int reserve, bool stops)
    {
        Assert.Equal(stops, FirstPrSearch.Stops(reserve));
        Assert.Equal(stops, FirstPrSearch.Next(100m, true, reserve) is null);
    }

    [Theory]
    [InlineData(5, 120)]
    [InlineData(4, 120)]
    [InlineData(3, 180)]
    [InlineData(2, 180)]
    public void The_rest_is_2_minutes_and_3_once_3_or_fewer_were_left(int reserve, int seconds) =>
        Assert.Equal(seconds, FirstPrSearch.RestSeconds(reserve));

    [Fact]
    public void The_next_load_is_the_load_done_plus_the_step_and_never_more_than_the_bar_can_hold()
    {
        Assert.Equal(40m, FirstPrSearch.Next(30m, lowerBody: true, 5));
        Assert.Equal(35m, FirstPrSearch.Next(30m, lowerBody: false, 5));
        Assert.Null(FirstPrSearch.Next(Kilograms.Max, lowerBody: false, 5));
    }

    [Theory]
    [InlineData("back squat", true)]
    [InlineData("deadlift", true)]
    [InlineData("hip thrust", true)]
    [InlineData("front squat", true)]
    [InlineData("bench press", false)]
    [InlineData("strict press", false)]
    [InlineData("sots press", false)]
    public void A_squat_a_deadlift_or_the_hip_thrust_is_lower_body_and_a_press_is_upper_body(string lift, bool lower) =>
        Assert.Equal(lower, FirstPrSearch.LowerBody(Catalogue.Find(lift)!));

    // The plan of the page: 10 with the empty bar, then the first set of 3.
    private static Session Plan()
    {
        var part = new PartFields(PartType.Strength, null, CapMinutes: "15", Lifts: [Bench], FirstPrSearch: true,
            Sets: [new("10", "20", 0, true), new("3", "25")]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1), planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    private static StrengthPart Saved(Session session) => session.Parts.OfType<StrengthPart>().Single();

    [Fact]
    public void The_plan_is_flagged_a_search_and_the_flag_is_kept_by_the_run_and_by_a_correction()
    {
        var plan = Plan();
        Assert.True(Saved(plan).FirstPrSearch);

        // The athlete found it with the first set: 1 rep left.
        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(10, 20), [1] = new(3, 25, RepsInReserve: 1) }, Day, Now));

        var sets = Saved(plan).Sets.OrderBy(s => s.Position).ToList();
        Assert.True(Saved(plan).FirstPrSearch);
        Assert.Equal([null, (short?)1], sets.Select(s => s.RepsInReserve));
        Assert.False(plan.IsPlanned);
    }

    [Fact]
    public void The_sets_the_run_added_keep_the_reps_in_reserve_in_the_order_they_were_done_and_the_heaviest_set_of_3_is_the_record()
    {
        var plan = Plan();
        var results = new Dictionary<int, RunResult> { [0] = new(10, 20), [1] = new(3, 25, RepsInReserve: 5) };
        // 5 or more left: +5 kg on a press, then 4 left: +2.5 kg, then 2 left: +2.5 kg, then 0 left: the max.
        var extras = new[]
        {
            new RunExtra(1, new RunResult(3, 30, RepsInReserve: 4)),
            new RunExtra(1, new RunResult(3, 32.5m, RepsInReserve: 2)),
            new RunExtra(1, new RunResult(3, 35, RepsInReserve: 0)),
        };

        Assert.True(SessionRun.Finish(plan, results, Day, Now, extras));

        Assert.Equal([(10, 20m, (short?)null), (3, 25m, 5), (3, 30m, 4), (3, 32.5m, 2), (3, 35m, 0)],
            Saved(plan).Sets.OrderBy(s => s.Position).Select(s => ((int)s.Reps, s.LoadKg, s.RepsInReserve)));
        var record = Assert.Single(AutomaticPrs.Apply(plan, [], Now).Added);
        Assert.Equal((3, 35m), (record.Reps, record.LoadKg));
    }

    [Fact]
    public void A_failed_set_ends_the_search_and_the_heaviest_completed_set_of_3_is_the_record()
    {
        var plan = Plan();
        var results = new Dictionary<int, RunResult> { [0] = new(10, 20), [1] = new(3, 25, RepsInReserve: 5) };
        var extras = new[] { new RunExtra(1, new RunResult(3, 30, RepsInReserve: 3)), new RunExtra(1, new RunResult(3, 32.5m, Failed: true)) };

        Assert.True(SessionRun.Finish(plan, results, Day, Now, extras));

        var record = Assert.Single(AutomaticPrs.Apply(plan, [], Now).Added);
        Assert.Equal(30m, record.LoadKg);
        Assert.Equal([false, false, false, true], Saved(plan).Sets.OrderBy(s => s.Position).Select(s => s.Failed));
    }

    [Fact]
    public void A_search_stopped_before_any_set_of_3_is_done_records_nothing()
    {
        var plan = Plan();

        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(10, 20) }, Day, Now));

        Assert.Empty(AutomaticPrs.Apply(plan, [], Now).Added);
        Assert.Single(Saved(plan).Sets);
    }

    [Fact]
    public void A_reserve_outside_0_to_5_is_not_kept_and_the_form_keeps_the_answers_and_the_flag()
    {
        var plan = Plan();
        SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(10, 20), [1] = new(3, 25, RepsInReserve: 1) }, Day, Now);
        var part = new PartFields(PartType.Strength, null, CapMinutes: "15", Lifts: [Bench], FirstPrSearch: true,
            Sets: [new("10", "20", 0, true), new("3", "25", RepsInReserve: 1), new("3", "30", RepsInReserve: 9)]);

        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1));

        Assert.Empty(errors);
        var saved = (StrengthPart)input!.Parts.Single();
        Assert.True(saved.FirstPrSearch);
        Assert.Equal([null, (short?)1, null], saved.Sets.OrderBy(s => s.Position).Select(s => s.RepsInReserve));
    }
}
