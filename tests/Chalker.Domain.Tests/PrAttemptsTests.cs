namespace Chalker.Domain.Tests;

// #547, ADR 0045: the ramp, the attempts and the target of a PR session, and the estimates they start from.
public class PrAttemptsTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, Movement> Lifts = Catalogue.All.Where(m => m.IsLift)
        .ToDictionary(m => Movement.KeyOf(m.Name), m => Movement.Seeded(m.Name, true, Now));

    private static Movement Lift(string key) => Lifts[key];

    private static RepMaxRecord Record(string lift, int reps, decimal load, DateOnly? on = null) =>
        RepMaxRecord.Create(Lift(lift).Id, new RepMaxInput.Valid(reps, load, on ?? new DateOnly(2026, 11, 1), null), Now);

    private static PrAttempt For(string lift, int reps, params RepMaxRecord[] records) =>
        PrAttempts.For(Lift(lift), Catalogue.Find(lift)!, reps, [.. Lifts.Values], records, Catalogue, Today);

    private static string Shape(IEnumerable<PrSet> sets) => string.Join(' ', sets.Select(s => $"{s.Reps}x{s.LoadKg / 1.00000000000000000000000000000m}"));

    private static string Shape(PrAttempt attempt) => Shape(attempt.Sets);

    [Fact]
    public void A_recorded_1RM_gets_the_ramp_the_attempts_and_a_target_2_point_5_percent_up()
    {
        var attempt = For("back squat", 1, Record("back squat", 1, 105));

        Assert.Equal(PrBasis.Record, attempt.Basis);
        Assert.Equal((105m, 107.5m, 2.5m), (attempt.ReferenceKg, attempt.TargetKg, attempt.Gain));
        // The mockup: 5 @ 50 %, 3 @ 70 %, 1 @ 85 % of the PR, then 92 %, 97 % and 100 % of the target.
        Assert.Equal("5x52.5 3x72.5 1x90 1x100 1x105 1x107.5", Shape(attempt));
        Assert.Equal([PrSetKind.Warmup, PrSetKind.Warmup, PrSetKind.Warmup, PrSetKind.Attempt, PrSetKind.Attempt, PrSetKind.Target], attempt.Sets.Select(s => s.Kind));
        Assert.Equal([90, 90, 180, 180, 180, 0], attempt.Sets.Select(s => s.RestSeconds));
    }

    [Fact]
    public void A_recorded_3RM_gets_two_attempts_of_3_and_4_minutes_of_rest()
    {
        var attempt = For("deadlift", 3, Record("deadlift", 3, 120));

        Assert.Equal("5x60 3x85 2x102.5 3x117.5 3x122.5", Shape(attempt));
        Assert.Equal([90, 90, 240, 240, 0], attempt.Sets.Select(s => s.RestSeconds));
        Assert.Equal(PrSetKind.Target, attempt.Sets[^1].Kind);
        // The 1RM the effort is told against: 120 x 1.1.
        Assert.Equal(132m, attempt.Max!.LoadKg);
    }

    [Fact]
    public void A_lift_that_is_dropped_gets_its_own_ramp_and_2_minutes_of_rest()
    {
        var attempt = For("snatch", 1, Record("snatch", 1, 80));

        Assert.Equal("3x40 2x55 1x65 1x70 1x77.5 1x80 1x82.5", Shape(attempt));
        Assert.All(attempt.Sets.Skip(3).Take(3), s => Assert.Equal(120, s.RestSeconds));
    }

    [Theory]
    [InlineData(20, 22.5)]
    [InlineData(100, 102.5)]
    [InlineData(105, 107.5)]
    [InlineData(150, 155)]
    public void The_target_is_the_PR_plus_2_point_5_percent_rounded_to_2_point_5_kg_and_at_least_2_point_5_kg_more(double pr, double target) =>
        Assert.Equal((decimal)target, PrAttempts.TargetOf((decimal)pr));

    [Fact]
    public void Without_a_record_at_the_rep_count_the_own_record_at_another_one_is_converted_and_rounded_down()
    {
        // 5RM 70 kg: 1RM 70 x 7/6 = 81.67, rounded down to 80.
        var attempt = For("front squat", 1, Record("front squat", 5, 70));

        Assert.Equal(PrBasis.Estimate, attempt.Basis);
        Assert.Equal((80m, false), (attempt.Estimate!.LoadKg, attempt.Estimate.FromAnotherLift));
        Assert.Equal(5, attempt.Estimate.FromReps);
        // 1RM 105 to a 5RM: 105 x 30 / 35 = 90.
        Assert.Equal(90m, For("back squat", 5, Record("back squat", 1, 105)).Estimate!.LoadKg);
    }

    [Fact]
    public void An_estimate_from_another_lift_is_an_open_ramp_with_no_fixed_target_and_names_the_lift()
    {
        // Clean from the back squat: 105 x 0.68 = 71.4, rounded down to 70 (the mockup).
        var attempt = For("clean", 1, Record("back squat", 1, 105));

        Assert.Equal(PrBasis.Estimate, attempt.Basis);
        Assert.Equal(70m, attempt.Estimate!.LoadKg);
        Assert.Equal(("Back squat", true), (attempt.Estimate.From.Name, attempt.Estimate.FromAnotherLift));
        Assert.Equal("3x35 2x50 1x55 1x62.5 1x65 1x70 1x72.5 1x72.5", Shape(attempt));
        Assert.Equal([PrSetKind.Target, PrSetKind.Extra, PrSetKind.Extra], attempt.Sets.Skip(5).Select(s => s.Kind));
        Assert.Equal(70m, attempt.TargetKg);
        Assert.Null(attempt.Gain);
        Assert.All(attempt.Sets.Skip(2).Take(5), s => Assert.Equal(120, s.RestSeconds));
        Assert.Equal(90, attempt.Sets[0].RestSeconds);
    }

    [Fact]
    public void The_hang_clean_is_estimated_at_0_point_90_of_the_clean()
    {
        // 100 x 0.90 = 90, where the old 0.95 gave 95.
        Assert.Equal(90m, For("hang clean", 1, Record("clean", 1, 100)).Estimate!.LoadKg);
    }

    [Fact]
    public void An_estimate_never_chains_two_links()
    {
        // The clean is estimated from the back squat, but the power clean would need squat to clean to power clean.
        Assert.Equal(PrBasis.FirstPr, For("power clean", 1, Record("back squat", 1, 105)).Basis);
        // A lift of the same family is one link.
        Assert.Equal(PrBasis.Estimate, For("power clean", 1, Record("clean", 1, 100)).Basis);
    }

    [Fact]
    public void A_link_runs_only_in_the_direction_listed()
    {
        // Deadlift from the back squat is listed, and the back squat from the deadlift, but never a snatch from a squat.
        Assert.Equal(PrBasis.Estimate, For("deadlift", 1, Record("back squat", 1, 100)).Basis);
        Assert.Equal(PrBasis.Estimate, For("back squat", 1, Record("deadlift", 1, 115)).Basis);
        Assert.Equal(PrBasis.FirstPr, For("snatch", 1, Record("back squat", 1, 100)).Basis);
        // A clean does not estimate a strength lift.
        Assert.Equal(PrBasis.FirstPr, For("front squat", 1, Record("clean", 1, 100)).Basis);
        Assert.Equal(PrBasis.FirstPr, For("strict press", 1, Record("push jerk", 1, 100)).Basis);
        Assert.Equal(PrBasis.FirstPr, For("bench press", 1, Record("back squat", 1, 100)).Basis);
    }

    [Fact]
    public void Among_several_sources_the_smallest_error_class_wins_then_the_most_recent_record_then_the_lower_estimate()
    {
        // Strict press: the push press and the bench press are both class B; the more recent record wins.
        var older = Record("push press", 1, 65, new DateOnly(2026, 10, 1));
        var recent = Record("bench press", 1, 100, new DateOnly(2026, 11, 1));
        Assert.Equal("Bench press", For("strict press", 1, older, recent).Estimate!.From.Name);
        Assert.Equal("Push press", For("strict press", 1, Record("push press", 1, 65, new DateOnly(2026, 11, 20)), recent).Estimate!.From.Name);
        // Same date: the lower estimate. Bench 100 x 0.65 = 65, push press 65 / 1.3 = 50.
        var same = new DateOnly(2026, 11, 1);
        Assert.Equal("Push press", For("strict press", 1, Record("push press", 1, 65, same), Record("bench press", 1, 100, same)).Estimate!.From.Name);
        // A class B link beats a more recent class C one: thruster from the clean and jerk, not from the front squat.
        var thruster = For("thruster", 1, Record("clean and jerk", 1, 100, new DateOnly(2026, 9, 1)), Record("back squat", 1, 120, new DateOnly(2026, 11, 1)));
        Assert.Equal("Clean and jerk", thruster.Estimate!.From.Name);
    }

    [Fact]
    public void The_lifts_whose_links_have_no_evidence_are_never_estimated_from_another_lift()
    {
        var records = new[] { Record("clean", 1, 100), Record("back squat", 1, 100), Record("deadlift", 1, 100), Record("snatch", 1, 80), Record("strict press", 1, 50) };

        foreach (var lift in new[] { "sots press", "muscle clean", "hang power snatch", "hip thrust" })
        {
            Assert.Equal(PrBasis.FirstPr, For(lift, 1, records).Basis);
        }
    }

    [Fact]
    public void A_record_is_not_used_before_its_date()
    {
        Assert.Equal(PrBasis.FirstPr, For("clean", 1, Record("back squat", 1, 105, Today.AddDays(1))).Basis);
    }

    [Fact]
    public void A_lift_with_nothing_to_estimate_from_starts_the_first_PR_search_from_the_empty_bar()
    {
        var attempt = For("sots press", 3);

        Assert.Equal(PrBasis.FirstPr, attempt.Basis);
        Assert.Null(attempt.TargetKg);
        Assert.Null(attempt.Max);
        // The plan holds 10 x the empty bar and the first set of 3; the rest of the chart is an example.
        Assert.Equal("10x20 3x25", Shape(attempt.PlanSets));
        Assert.Equal("10x20 3x25 3x30 3x35 3x37.5 3x40", Shape(attempt));
        Assert.Equal([PrSetKind.Warmup, PrSetKind.Attempt], attempt.PlanSets.Select(s => s.Kind));
        Assert.All(attempt.Sets.Skip(2), s => Assert.Equal(PrSetKind.Example, s.Kind));
    }

    [Fact]
    public void The_first_set_of_3_of_a_lower_body_lift_is_10_kg_up_and_a_dropped_lift_starts_with_a_single()
    {
        Assert.Equal("10x20 3x30", Shape(For("hip thrust", 3).PlanSets));

        var hang = For("hang power snatch", 1);
        Assert.Equal((PrBasis.FirstPr, 1), (hang.Basis, hang.Reps));
        Assert.Equal("3x20 1x30", Shape(hang.PlanSets));
    }

    [Fact]
    public void No_load_is_under_the_empty_bar_or_off_the_2_point_5_kg_grid()
    {
        var attempt = For("back squat", 1, Record("back squat", 1, 20));

        Assert.All(attempt.Sets, s => Assert.True(s.LoadKg >= 20m && s.LoadKg % 2.5m == 0));
    }

    // ADR 0056: the attempt once the athlete changed its sets.
    private static PrAttempt With(string lift, PrAttempt proposed, bool flagged, params (int Reps, decimal LoadKg, bool Warmup)[] sets) =>
        PrAttempts.With(proposed, Catalogue.Find(lift)!, sets, flagged);

    private static string Kinds(PrAttempt attempt) => string.Concat(attempt.Sets.Select(s => s.Kind.ToString()[0..2] + ' ')).TrimEnd();

    [Theory]
    [InlineData("back squat", 1, 105)]
    [InlineData("deadlift", 3, 120)]
    [InlineData("snatch", 1, 80)]
    [InlineData("clean", 1, 0)]
    [InlineData("sots press", 3, 0)]
    [InlineData("hang power snatch", 1, 0)]
    public void Sets_left_as_they_were_give_the_attempt_proposed(string lift, int reps, double pr)
    {
        // The clean is estimated from the squat; the last two have nothing to go on.
        RepMaxRecord[] records = pr > 0 ? [Record(lift, reps, (decimal)pr)] : lift == "clean" ? [Record("back squat", 1, 105)] : [];
        var proposed = For(lift, reps, records);
        (int, decimal, bool)[] sets = [.. proposed.PlanSets.Select(s => (s.Reps, s.LoadKg, s.Kind == PrSetKind.Warmup))];

        foreach (var flagged in new[] { true, false })
        {
            // With the warm-up feature off, no set is flagged: those lighter than the first attempt are the warm-up.
            var same = With(lift, proposed, flagged, [.. sets.Select(s => (s.Item1, s.Item2, flagged && s.Item3))]);
            Assert.Equal(proposed.Sets, same.Sets);
            Assert.Equal(proposed.TargetKg, same.TargetKg);
        }
    }

    [Fact]
    public void The_target_of_a_recorded_PR_is_the_heaviest_set_that_beats_it_at_the_reps_attempted_or_none()
    {
        var proposed = For("back squat", 1, Record("back squat", 1, 105));

        var up = With("back squat", proposed, true, (5, 52.5m, true), (1, 107.5m, false), (1, 110, false), (1, 100, false));
        Assert.Equal((110m, 5m, "Wa At Ta At"), (up.TargetKg, up.Gain, Kinds(up)));

        // Three reps at 107.5 kg are not an attempt at the 1RM, nor is a warm-up set.
        var none = With("back squat", proposed, true, (1, 110, true), (3, 107.5m, false), (1, 105, false));
        Assert.Equal((null, null, "Wa At At"), (none.TargetKg, none.Gain, Kinds(none)));
        Assert.Equal((105m, proposed.Max), (none.ReferenceKg, none.Max));
    }

    [Fact]
    public void The_target_of_an_estimate_is_the_first_set_that_reaches_it_and_the_next_are_extra()
    {
        var proposed = For("clean", 1, Record("back squat", 1, 105));
        Assert.Equal(70m, proposed.ReferenceKg);

        var up = With("clean", proposed, true, (3, 35, true), (1, 67.5m, false), (1, 72.5m, false), (1, 75, false));
        Assert.Equal((72.5m, "Wa At Ta Ex"), (up.TargetKg, Kinds(up)));
        Assert.Null(With("clean", proposed, true, (3, 35, true), (1, 67.5m, false)).TargetKg);
    }

    [Fact]
    public void The_examples_of_a_first_PR_start_again_from_the_last_set() =>
        Assert.Equal("10x20 3x30 3x35 3x40 3x42.5 3x45", Shape(With("sots press", For("sots press", 3), true, (10, 20, true), (3, 30, false))));
}
