namespace Chalker.Domain.Tests;

// ADR 0047, #9: an attempt compared with the athlete's others of the same version, derived on each view.
public sealed class BenchmarkComparisonTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 18, 30, 0);
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly BenchmarkCatalogue Catalogue = BenchmarkCatalogue.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "benchmarks.json")), Movements);

    private static PartFields Finished(int seconds, string version = "rx", string key = "fran") =>
        new(PartType.ForTime, "x", CapMinutes: "12", Outcome: ForTimeOutcome.Finished, TimeMinutes: (seconds / 60).ToString(System.Globalization.CultureInfo.InvariantCulture), TimeSeconds: (seconds % 60).ToString(System.Globalization.CultureInfo.InvariantCulture), BenchmarkKey: key, BenchmarkVersion: version);

    /// <summary>A Fran stopped by the cap with <paramref name="reps"/> missing.</summary>
    private static PartFields Capped(int reps, string version = "rx") =>
        new(PartType.ForTime, "x", CapMinutes: "12", Outcome: ForTimeOutcome.Capped, RepsMissing: reps.ToString(System.Globalization.CultureInfo.InvariantCulture), BenchmarkKey: "fran", BenchmarkVersion: version);

    /// <summary>The same, saved before ADR 0053 with the reps done.</summary>
    private static PartFields CappedDone(int reps) =>
        Capped(1) with { RepsMissing = null, RepsAtCap = reps.ToString(System.Globalization.CultureInfo.InvariantCulture) };

    private static PartFields Emom(int total) =>
        new(PartType.Emom, "x", IntervalSeconds: "60", IntervalCount: "30", TotalReps: total.ToString(System.Globalization.CultureInfo.InvariantCulture), BenchmarkKey: "chelsea", BenchmarkVersion: "rx");

    /// <summary>A Cindy: a round of <paramref name="roundReps"/> reps in one line, as many rounds as given.</summary>
    private static PartFields Amrap(int rounds, int extra, params string[] lineReps) =>
        new(PartType.Amrap, "x", DurationMinutes: "20", Rounds: rounds.ToString(System.Globalization.CultureInfo.InvariantCulture), ExtraReps: extra.ToString(System.Globalization.CultureInfo.InvariantCulture), BenchmarkKey: "cindy", BenchmarkVersion: "rx",
            Movements: [.. lineReps.Select(r => new LineFields(Guid.NewGuid(), r))]);

    /// <summary>The attempts of one session on a day, one per part, in the order given.</summary>
    private static List<BenchmarkComparison.Attempt> Session(string day, string time, params PartFields[] parts)
    {
        var performed = DateTime.Parse($"{day} {time}", System.Globalization.CultureInfo.InvariantCulture);
        var (value, errors) = SessionInput.Validate(performed, null, parts, Now, benchmarks: Catalogue);
        Assert.True(errors.Count == 0, string.Join(",", errors.Select(e => $"{e}")));
        var session = Domain.Session.Create(value!, new DateTimeOffset(Now, TimeSpan.Zero));
        return [.. session.Parts.Select(p => new BenchmarkComparison.Attempt(session.PerformedOn, session.PerformedAt, p))];
    }

    private static List<BenchmarkComparison.Attempt> History(params (string Day, PartFields Part)[] sessions) =>
        [.. sessions.SelectMany(s => Session(s.Day, "18:30", s.Part))];

    private static BenchmarkComparison.Result Last(List<BenchmarkComparison.Attempt> attempts) => BenchmarkComparison.Of(attempts[^1], attempts);

    [Fact]
    public void A_first_attempt_has_nothing_to_compare()
    {
        var result = Last(History(("2026-12-01", Finished(300))));

        Assert.True(result.IsFirst);
        Assert.Null(result.Previous);
        Assert.Null(result.Best);
        Assert.False(result.IsNewBest);
        Assert.Null(result.VsPrevious);
        Assert.Null(result.VsBest);
    }

    [Fact]
    public void The_attempts_of_another_version_are_not_compared()
    {
        var result = Last(History(("2026-11-01", Finished(200, "scaled")), ("2026-12-01", Finished(300))));

        Assert.True(result.IsFirst);
    }

    [Fact]
    public void A_shorter_time_is_better_than_the_previous_and_a_new_best_in_seconds_and_per_cent_of_the_other_figure()
    {
        var result = Last(History(("2026-10-20", Finished(288)), ("2026-12-03", Finished(295)), ("2026-12-17", Finished(271))));

        Assert.True(result.IsNewBest);
        Assert.Equal(295, ((ForTimePart)result.Previous!.Part).TimeSeconds);
        Assert.Equal(288, ((ForTimePart)result.Best!.Part).TimeSeconds);
        Assert.Equal(new BenchmarkComparison.Difference(1, -24, -24 * 100m / 295, DifferenceUnit.Seconds, CappedSide.None, false), result.VsPrevious);
        Assert.Equal(-17, result.VsBest!.Amount);
        Assert.True(result.VsBest.Normal);
    }

    [Fact]
    public void A_longer_time_is_worse_and_not_a_new_best()
    {
        var result = Last(History(("2026-12-10", Finished(271)), ("2026-12-17", Finished(302))));

        Assert.False(result.IsNewBest);
        Assert.Equal(-1, result.VsPrevious!.Sign);
        Assert.Equal(31, result.VsPrevious.Amount);
        Assert.Equal(271, ((ForTimePart)result.Best!.Part).TimeSeconds);
    }

    [Fact]
    public void An_equal_result_is_equal_and_on_equal_results_the_earliest_is_the_best()
    {
        var attempts = History(("2026-10-01", Finished(300)), ("2026-11-01", Finished(300)), ("2026-12-01", Finished(300)));
        var result = Last(attempts);

        Assert.Equal(0, result.VsPrevious!.Sign);
        Assert.False(result.IsNewBest);
        Assert.Same(attempts[0].Part, result.Best!.Part);
        Assert.Same(attempts[0].Part, BenchmarkComparison.Best(attempts)!.Part);
    }

    [Theory]
    [InlineData(300, 317, true)]  // 5.67 %: under 6 %
    [InlineData(300, 318, false)] // exactly 6 %: not under
    [InlineData(300, 319, false)]
    [InlineData(300, 283, true)]  // better, 5.67 %
    [InlineData(300, 282, false)] // better, exactly 6 %
    public void A_difference_under_6_per_cent_of_the_other_figure_is_normal(int previous, int now, bool normal)
    {
        var result = Last(History(("2026-12-01", Finished(previous)), ("2026-12-17", Finished(now))));

        Assert.Equal(normal, result.VsPrevious!.Normal);
    }

    [Fact]
    public void The_percentage_is_of_the_other_attempts_figure()
    {
        // 10 s more than 100 s is 10 %; 10 s less than 110 s is 9.09 %.
        Assert.Equal(10m, Last(History(("2026-12-01", Finished(100)), ("2026-12-17", Finished(110)))).VsPrevious!.Percent);
        Assert.Equal(-10m * 100 / 110, Last(History(("2026-12-01", Finished(110)), ("2026-12-17", Finished(100)))).VsPrevious!.Percent);
    }

    [Fact]
    public void A_finished_time_beats_a_capped_result_with_no_figure_and_says_which_was_capped()
    {
        var better = Last(History(("2026-12-01", Capped(72)), ("2026-12-17", Finished(700))));
        var worse = Last(History(("2026-12-01", Finished(700)), ("2026-12-17", Capped(72))));

        Assert.Equal(new BenchmarkComparison.Difference(1, null, null, DifferenceUnit.Seconds, CappedSide.Other, false), better.VsPrevious);
        Assert.True(better.IsNewBest);
        Assert.Equal(new BenchmarkComparison.Difference(-1, null, null, DifferenceUnit.Seconds, CappedSide.This, false), worse.VsPrevious);
        Assert.False(worse.IsNewBest);
    }

    [Fact]
    public void Of_two_capped_results_the_one_with_fewer_reps_missing_is_better()
    {
        var result = Last(History(("2026-11-01", Capped(20)), ("2026-12-17", Capped(15))));

        Assert.Equal(new BenchmarkComparison.Difference(1, -5, -25m, DifferenceUnit.RepsMissing, CappedSide.None, false), result.VsPrevious);
        Assert.True(result.IsNewBest);
    }

    // #749: a score in reps done has no order with one in reps missing, and hides none of them.
    [Fact]
    public void Reps_done_and_reps_missing_are_never_compared()
    {
        var history = History(("2026-11-01", CappedDone(60)), ("2026-11-20", Capped(20)), ("2026-12-01", Capped(15)));
        var first = BenchmarkComparison.Of(history[1], history);

        Assert.Equal(new BenchmarkComparison.Difference(0, null, null, DifferenceUnit.Reps, CappedSide.Unlike, false), first.VsPrevious);
        Assert.False(first.IsNewBest);
        Assert.Equal(CappedSide.Unlike, BenchmarkComparison.Compare(history[0].Part, history[1].Part).Capped);
        Assert.Same(history[1], Last(history).Best);
        Assert.True(Last(history).IsNewBest);
        Assert.Same(history[2], BenchmarkComparison.Best(history));
        Assert.Same(history[0], BenchmarkComparison.Best(history.Take(1)));
        // Two scores in reps done compare as they did.
        Assert.Equal(1, Last(History(("2026-11-01", CappedDone(60)), ("2026-11-20", CappedDone(72)))).VsPrevious!.Sign);
    }

    [Fact]
    public void A_capped_result_against_an_earlier_finished_best_has_no_figure_for_the_best_but_one_for_the_previous()
    {
        var result = Last(History(("2026-09-02", Finished(690)), ("2026-11-20", Capped(20)), ("2026-12-17", Capped(15))));

        Assert.False(result.IsNewBest);
        Assert.Equal(-5, result.VsPrevious!.Amount);
        Assert.Equal(new BenchmarkComparison.Difference(-1, null, null, DifferenceUnit.Seconds, CappedSide.This, false), result.VsBest);
    }

    [Fact]
    public void An_amrap_orders_rounds_then_extra_reps()
    {
        Assert.Equal(1, Last(History(("2026-12-01", Amrap(17, 22, "5", "10", "15")), ("2026-12-17", Amrap(18, 0, "5", "10", "15")))).VsPrevious!.Sign);
        Assert.Equal(1, Last(History(("2026-12-01", Amrap(17, 3, "5", "10", "15")), ("2026-12-17", Amrap(17, 4, "5", "10", "15")))).VsPrevious!.Sign);
        Assert.Equal(0, Last(History(("2026-12-01", Amrap(17, 3, "5", "10", "15")), ("2026-12-17", Amrap(17, 3, "5", "10", "15")))).VsPrevious!.Sign);
        // A score given as a number of reps (ADR 0053) is compared by the reps: 130 are more than 4 rounds of 30.
        Assert.Equal(1, Last(History(("2026-12-01", Amrap(4, 0, "5", "10", "15")), ("2026-12-17", Amrap(0, 130, "5", "10", "15")))).VsPrevious!.Sign);
        Assert.Equal(-1, Last(History(("2026-12-01", Amrap(4, 0, "5", "10", "15")), ("2026-12-17", Amrap(0, 110, "5", "10", "15")))).VsPrevious!.Sign);
    }

    [Fact]
    public void An_amrap_difference_is_in_total_reps_of_the_attempts_own_round()
    {
        // 17 × 30 + 22 = 532; 18 × 30 + 7 = 547.
        var result = Last(History(("2026-11-26", Amrap(17, 22, "5", "10", "15")), ("2026-12-17", Amrap(18, 7, "5", "10", "15"))));

        Assert.Equal(15, result.VsPrevious!.Amount);
        Assert.Equal(15 * 100m / 532, result.VsPrevious.Percent);
        Assert.Equal(DifferenceUnit.Reps, result.VsPrevious.Unit);
        Assert.True(result.VsPrevious.Normal);
    }

    [Fact]
    public void A_modified_round_counts_as_it_was_done_and_the_order_stays_rounds_then_reps()
    {
        // Lighter round of 20 reps: 18 rounds = 360 + 7 = 367 reps, against 17 × 30 + 22 = 532, and still better: more rounds.
        var result = Last(History(("2026-11-26", Amrap(17, 22, "5", "10", "15")), ("2026-12-17", Amrap(18, 7, "5", "5", "10"))));

        Assert.Equal(1, result.VsPrevious!.Sign);
        Assert.Equal(367 - 532, result.VsPrevious.Amount);
        Assert.Equal(20, BenchmarkComparison.RoundReps((AmrapPart)result.Attempt.Part));
        Assert.Equal(367, BenchmarkComparison.TotalReps((AmrapPart)result.Attempt.Part));
    }

    [Fact]
    public void A_set_counted_in_metres_or_seconds_counts_that_and_a_rest_counts_nothing()
    {
        var part = new PartFields(PartType.Amrap, "x", DurationMinutes: "20", Rounds: "2", ExtraReps: "0", BenchmarkKey: "cindy", BenchmarkVersion: "rx",
            Movements: [new LineFields(Guid.NewGuid(), null, [new("m", "200")]), new LineFields(Guid.NewGuid(), "10"), new LineFields(Guid.NewGuid(), null, null, true)]);
        var attempt = Session("2026-12-17", "18:30", part)[0];

        Assert.Equal(210, BenchmarkComparison.RoundReps((AmrapPart)attempt.Part));
        Assert.Equal(420, BenchmarkComparison.TotalReps((AmrapPart)attempt.Part));
    }

    [Fact]
    public void An_emom_compares_its_total_reps()
    {
        var result = Last(History(("2026-12-01", Emom(850)), ("2026-12-17", Emom(870))));

        Assert.Equal(new BenchmarkComparison.Difference(1, 20, 20 * 100m / 850, DifferenceUnit.Reps, CappedSide.None, true), result.VsPrevious);
        Assert.True(result.IsNewBest);
    }

    [Fact]
    public void A_later_attempt_does_not_change_what_an_earlier_one_shows()
    {
        var attempts = History(("2026-10-01", Finished(300)), ("2026-11-01", Finished(280)), ("2026-12-01", Finished(200)));
        var before = BenchmarkComparison.Of(attempts[1], attempts.Take(2));
        var after = BenchmarkComparison.Of(attempts[1], attempts);

        Assert.Equal(before, after);
        Assert.True(after.IsNewBest);
        Assert.Same(attempts[0].Part, after.Previous!.Part);
    }

    [Fact]
    public void Attempts_are_ordered_by_date_then_time_then_position()
    {
        var morning = Session("2026-12-17", "08:00", Finished(300));
        var evening = Session("2026-12-17", "18:30", Finished(310), Finished(290));
        var earlier = Session("2026-12-16", "23:00", Finished(320));
        List<BenchmarkComparison.Attempt> all = [.. evening, .. morning, .. earlier];

        var second = BenchmarkComparison.Of(evening[1], all);
        var first = BenchmarkComparison.Of(evening[0], all);

        Assert.Same(evening[0].Part, second.Previous!.Part);
        Assert.Same(morning[0].Part, first.Previous!.Part);
        Assert.Same(earlier[0].Part, BenchmarkComparison.Of(morning[0], all).Previous!.Part);
    }

    [Fact]
    public void The_best_of_each_version_is_found_among_attempts_of_every_version()
    {
        var attempts = History(("2026-10-01", Finished(300)), ("2026-11-01", Finished(280)), ("2026-11-05", Finished(400, "scaled")), ("2026-12-01", Finished(350, "scaled")));

        var best = BenchmarkComparison.BestOfEachVersion(attempts);

        Assert.Equal(new HashSet<Guid> { attempts[1].Part.Id, attempts[3].Part.Id }, best);
    }
}
