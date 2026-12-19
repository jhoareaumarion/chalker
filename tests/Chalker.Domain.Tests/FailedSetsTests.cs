namespace Chalker.Domain.Tests;

// #570, ADR 0045: a Force set said failed in the run is saved as failed and never becomes a record.
public class FailedSetsTests
{
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly DateTime Day = new(2026, 12, 10, 18, 0, 0);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    // A PR attempt as the PR session page writes it: two warm-up sets, then rising attempts of 1.
    private static readonly (string Reps, string Load, bool Warmup)[] Attempt =
        [("5", "50", true), ("3", "70", true), ("1", "100", false), ("1", "105", false), ("1", "107.5", false)];

    private static Session Plan(params (string Reps, string Load, bool Warmup)[] sets)
    {
        var part = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [Squat],
            Sets: [.. sets.Select(s => new SetFields(s.Reps, s.Load, 0, s.Warmup))]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1), planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    private static Dictionary<int, RunResult> AsPlanned(Session plan) =>
        SessionRun.Steps(plan).Select((s, i) => (s, i)).ToDictionary(x => x.i, x => new RunResult(x.s.Reps, x.s.LoadKg));

    private static StrengthPart Saved(Session plan) => plan.Parts.OfType<StrengthPart>().Single();

    [Fact]
    public void A_failed_set_keeps_its_load_and_reps_and_a_plan_done_as_written_is_no_longer_kept_as_it_was()
    {
        var plan = Plan(Attempt);
        var results = AsPlanned(plan);
        results[4] = results[4] with { Failed = true };

        Assert.True(SessionRun.Finish(plan, results, Day, Now));

        var sets = Saved(plan).Sets.OrderBy(s => s.Position).ToList();
        Assert.Equal([false, false, false, false, true], sets.Select(s => s.Failed));
        Assert.Equal((1, 107.5m), (sets[4].Reps, sets[4].LoadKg));
        Assert.False(plan.IsPlanned);
    }

    [Fact]
    public void A_retry_and_a_lower_load_are_saved_after_the_failed_attempt_in_the_order_they_were_done()
    {
        var plan = Plan(Attempt);
        var results = AsPlanned(plan);
        results[3] = results[3] with { Failed = true };
        results.Remove(4);
        var extras = new[] { new RunExtra(3, new RunResult(1, 105, Failed: true)), new RunExtra(3, new RunResult(1, 102.5m)) };

        Assert.True(SessionRun.Finish(plan, results, Day, Now, extras));

        Assert.Equal([(5, 50m, false), (3, 70m, false), (1, 100m, false), (1, 105m, true), (1, 105m, true), (1, 102.5m, false)],
            Saved(plan).Sets.OrderBy(s => s.Position).Select(s => ((int)s.Reps, s.LoadKg, s.Failed)));
    }

    [Fact]
    public void An_extra_set_is_ignored_after_a_warm_up_or_a_step_that_does_not_exist()
    {
        var plan = Plan(Attempt);
        var results = AsPlanned(plan);

        Assert.True(SessionRun.Finish(plan, results, Day, Now, [new RunExtra(0, new RunResult(5, 50)), new RunExtra(99, new RunResult(1, 90))]));

        Assert.Equal(5, Saved(plan).Sets.Count);
    }

    [Fact]
    public void A_failed_set_heavier_than_the_PR_is_never_recorded_and_is_not_offered()
    {
        var plan = Plan(Attempt);
        var results = AsPlanned(plan);
        results[4] = results[4] with { Failed = true };
        results[3] = results[3] with { Failed = true };
        SessionRun.Finish(plan, results, Day, Now);

        var recorded = AutomaticPrs.Apply(plan, [], Now).Added;

        // Only the 100 kg set that was lifted counts.
        Assert.Equal([100m], recorded.Select(r => r.LoadKg));
        Assert.Equal([100m], AutomaticPrs.OffersOf(plan, []).Select(o => o.Set.LoadKg));
    }

    [Fact]
    public void A_record_of_the_session_goes_when_only_a_failed_set_is_left_at_its_load()
    {
        var plan = Plan(Attempt);
        SessionRun.Finish(plan, AsPlanned(plan), Day, Now);
        var record = AutomaticPrs.Apply(plan, [], Now).Added.Single();
        Assert.Equal(107.5m, record.LoadKg);

        // The set is corrected afterwards: it failed.
        var part = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [Squat],
            Sets: [.. Attempt.Select((s, i) => new SetFields(s.Reps, s.Load, 0, s.Warmup, Failed: i == 4))]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1));
        Assert.Empty(errors);
        plan.Replace(input!, Now);

        var outcome = AutomaticPrs.Apply(plan, [record], Now);

        Assert.Equal([107.5m], outcome.Removed.Select(r => r.LoadKg));
        Assert.Equal([105m], outcome.Added.Select(r => r.LoadKg));
    }

    [Fact]
    public void The_score_is_the_heaviest_set_lifted_and_failed_sets_group_apart()
    {
        var part = new StrengthPart([(Squat, 1, 100m), (Squat, 1, 105m), (Squat, 1, 105m)], 1200, null, null, new HashSet<int> { 1, 2 });

        Assert.Equal([(Squat, 100m)], part.Heaviest());
        Assert.Equal([(1, 1, 100m, false, false, (int?)null), (2, 1, 105m, false, true, (int?)null)], part.GroupedSets(Squat));
    }

    [Fact]
    public void A_part_is_a_PR_attempt_when_warm_ups_are_followed_by_rising_sets_of_one_rep_count_of_one_lift()
    {
        Assert.True(PrAttempts.IsAttempt(Saved(Plan(Attempt))));
        Assert.True(PrAttempts.IsAttempt(Saved(Plan(("5", "50", true), ("5", "100", false), ("5", "105", false)))));
        // The last sets of a light estimate round to the same load (#711).
        Assert.True(PrAttempts.IsAttempt(Saved(Plan(("3", "35", true), ("1", "70", false), ("1", "72.5", false), ("1", "72.5", false)))));
    }

    [Theory]
    [InlineData("5x5 at one load", "5,50,true;5,100,false;5,100,false;5,100,false")]
    [InlineData("a load that goes down", "5,50,true;3,100,false;3,95,false;3,105,false")]
    [InlineData("no warm-up flag", "3,100,false;3,105,false")]
    [InlineData("a single work set", "5,50,true;1,100,false")]
    [InlineData("a rep count that is not 1, 3 or 5", "5,50,true;2,100,false;2,105,false")]
    [InlineData("reps that differ", "5,50,true;3,100,false;1,105,false")]
    [InlineData("a warm-up after a work set", "5,50,true;1,100,false;1,105,false;1,60,true")]
    public void An_ordinary_Force_part_is_not_a_PR_attempt(string why, string sets)
    {
        var parsed = sets.Split(';').Select(s => s.Split(',')).Select(s => (s[0], s[1], bool.Parse(s[2]))).ToArray();

        Assert.False(PrAttempts.IsAttempt(Saved(Plan(parsed))), why);
    }
}
