namespace Chalker.Domain.Tests;

// #874, ADR 0060 rule 2: the PRs worth attempting.
public class PrsToAttemptTests
{
    private static readonly Guid Deadlift = Guid.NewGuid();
    private static readonly Guid Clean = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 21);
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<Guid, bool> Lifts = new Dictionary<Guid, bool> { [Deadlift] = false, [Squat] = false, [Clean] = true };

    private static RepMaxRecord Record(Guid lift, int reps, decimal load) =>
        RepMaxRecord.Create(lift, RepMaxInput.Validate(reps, load.ToString(System.Globalization.CultureInfo.InvariantCulture), Today.AddDays(-200), null, Today).Value!, Now);

    private static Session Wod(PartType type, DateOnly on, Guid lift, string reps, string kg, bool warmup = false, bool pair = false)
    {
        var part = new PartFields(type, null, CapMinutes: type == PartType.ForTime ? "10" : null, DurationMinutes: type == PartType.Amrap ? "10" : null, Times: type == PartType.Accessory ? "1" : null,
            Rounds: type == PartType.Amrap ? "5" : null, ExtraReps: type == PartType.Amrap ? "0" : null,
            Outcome: type == PartType.ForTime ? ForTimeOutcome.Finished : null, TimeMinutes: type == PartType.ForTime ? "8" : null, TimeSeconds: type == PartType.ForTime ? "0" : null,
            IntervalSeconds: type == PartType.Emom ? "60" : null, IntervalCount: type == PartType.Emom ? "10" : null, TotalReps: type == PartType.Emom ? "50" : null,
            Movements: [new LineFields(lift, reps, [new QuantityFields("kg", kg, Pair: pair)], Warmup: warmup)]);
        var at = on.ToDateTime(new TimeOnly(18, 0));
        var (input, errors) = SessionInput.Validate(at, null, [part], at.AddHours(1));
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    private static Session Force(DateOnly on, Guid lift, string reps, string kg, bool warmup = false)
    {
        var part = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [lift], Sets: [new SetFields(reps, kg, 0, warmup)]);
        var at = on.ToDateTime(new TimeOnly(18, 0));
        var (input, errors) = SessionInput.Validate(at, null, [part], at.AddHours(1));
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    private static IReadOnlyList<PrToAttempt> Attempts(IEnumerable<Session> sessions, RepMaxRecord[] records, IReadOnlyDictionary<(Guid, int), decimal>? dismissed = null) =>
        [.. PrsToAttempt.Of(sessions, records, Lifts, Today, dismissed).SelectMany(l => l.Attempts)];

    [Fact]
    public void Five_reps_at_100_kg_in_a_WOD_give_a_1RM_of_115_and_a_3RM_of_105_where_a_record_exists()
    {
        var wod = Wod(PartType.ForTime, Today.AddDays(-1), Deadlift, "5", "100");

        var attempts = Attempts([wod], [Record(Deadlift, 1, 110), Record(Deadlift, 3, 100)]);

        Assert.Equal([(1, 110m, 115m), (3, 100m, 105m)], attempts.Select(a => (a.Reps, a.PrKg, a.EstimateKg)));
        Assert.All(attempts, a => Assert.Equal(new PrSourceSet(wod.Id, PrSourcePart.ForTime, 5, 100, Today.AddDays(-1)), a.Source));
    }

    [Fact]
    public void A_Force_set_of_a_lift_that_is_not_among_the_lifts_asked_for_is_left_out()
    {
        var other = Guid.NewGuid();

        var attempts = Attempts([Force(Today, other, "5", "140"), Wod(PartType.ForTime, Today, Deadlift, "5", "100")], [Record(Deadlift, 1, 110)]);

        Assert.Equal([115m], attempts.Select(a => a.EstimateKg));
    }

    [Fact]
    public void Twelve_reps_in_a_For_Time_read_as_five()
    {
        var attempts = Attempts([Wod(PartType.ForTime, Today, Deadlift, "12", "100")], [Record(Deadlift, 1, 110), Record(Deadlift, 3, 100)]);

        Assert.Equal([115m, 105m], attempts.Select(a => a.EstimateKg));
        Assert.All(attempts, a => Assert.Equal(5, a.Source.Reps));
    }

    [Fact]
    public void A_rep_count_without_a_record_gets_no_PR_to_attempt()
    {
        Assert.Empty(Attempts([Wod(PartType.Amrap, Today, Deadlift, "5", "100")], []));
        Assert.Equal([1], Attempts([Wod(PartType.Amrap, Today, Deadlift, "5", "100")], [Record(Deadlift, 1, 110)]).Select(a => a.Reps));
    }

    [Fact]
    public void The_estimate_must_beat_the_PR_by_2_5_kg()
    {
        var wod = Wod(PartType.Emom, Today, Deadlift, "5", "100");

        Assert.Empty(Attempts([wod], [Record(Deadlift, 1, 115)]));
        Assert.Single(Attempts([wod], [Record(Deadlift, 1, 112.5m)]));
    }

    [Fact]
    public void The_estimate_is_rounded_down_to_2_5_kg_and_the_5RM_is_the_load_of_a_five_rep_set()
    {
        // 95 x 5: e1RM 110.83, 1RM 110, 3RM 100.75 -> 100, 5RM 95.
        var attempts = Attempts([Wod(PartType.ForTime, Today, Squat, "5", "95")], [Record(Squat, 1, 105), Record(Squat, 3, 95), Record(Squat, 5, 87.5m)]);

        Assert.Equal([110m, 100m, 95m], attempts.Select(a => a.EstimateKg));
    }

    [Fact]
    public void A_Renfo_set_and_a_Force_set_count_up_to_10_reps_a_WOD_set_at_5_at_most()
    {
        var records = new[] { Record(Squat, 1, 60) };

        Assert.Single(Attempts([Wod(PartType.Accessory, Today, Squat, "10", "60")], records));
        Assert.Empty(Attempts([Wod(PartType.Accessory, Today, Squat, "11", "60")], records));
        Assert.Single(Attempts([Force(Today, Squat, "10", "60")], records));
        Assert.Empty(Attempts([Force(Today, Squat, "11", "60")], records));
        Assert.Equal(5, Attempts([Wod(PartType.Amrap, Today, Squat, "40", "60")], records).Single().Source.Reps);
    }

    [Fact]
    public void A_warm_up_a_pair_of_bells_and_a_plan_count_for_nothing()
    {
        var records = new[] { Record(Squat, 1, 60) };

        Assert.Empty(Attempts([Force(Today, Squat, "5", "100", warmup: true)], records));
        Assert.Empty(Attempts([Wod(PartType.Accessory, Today, Squat, "5", "100", warmup: true)], records));
        Assert.Empty(Attempts([Wod(PartType.Accessory, Today, Squat, "5", "100", pair: true)], records));
        var plan = SessionRunTests.Plan(new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [Squat], Sets: [new("5", "100")]));
        Assert.Empty(Attempts([plan], records));
    }

    [Fact]
    public void A_set_leaves_after_12_weeks()
    {
        var records = new[] { Record(Squat, 1, 60) };

        Assert.Single(Attempts([Wod(PartType.Amrap, Today.AddDays(-84), Squat, "5", "100")], records));
        Assert.Empty(Attempts([Wod(PartType.Amrap, Today.AddDays(-85), Squat, "5", "100")], records));
    }

    [Fact]
    public void A_drop_lift_gets_a_1RM_only_from_sets_of_3_reps_or_fewer()
    {
        var records = new[] { Record(Clean, 1, 60), Record(Clean, 3, 50) };

        var attempts = Attempts([Wod(PartType.Amrap, Today, Clean, "3", "80")], records);
        Assert.Equal([(1, 87.5m)], attempts.Select(a => (a.Reps, a.EstimateKg)));
        Assert.Empty(Attempts([Wod(PartType.Amrap, Today, Clean, "4", "80")], records));
        Assert.Empty(Attempts([Wod(PartType.ForTime, Today, Clean, "12", "80")], records));
    }

    [Fact]
    public void The_highest_estimate_wins_then_the_most_recent_set()
    {
        var records = new[] { Record(Squat, 1, 60) };
        var heavy = Wod(PartType.Amrap, Today.AddDays(-10), Squat, "5", "100");
        var light = Wod(PartType.Amrap, Today.AddDays(-2), Squat, "5", "90");
        var same = Wod(PartType.ForTime, Today.AddDays(-1), Squat, "5", "100");

        Assert.Equal(heavy.Id, Attempts([light, heavy], records).Single().Source.SessionId);
        Assert.Equal(same.Id, Attempts([same, heavy], records).Single().Source.SessionId);
    }

    [Fact]
    public void A_dismissed_PR_stays_hidden_until_a_higher_estimate()
    {
        var records = new[] { Record(Squat, 1, 60) };
        var wod = Wod(PartType.Amrap, Today, Squat, "5", "100");

        Assert.Empty(Attempts([wod], records, new Dictionary<(Guid, int), decimal> { [(Squat, 1)] = 115m }));
        Assert.Single(Attempts([wod], records, new Dictionary<(Guid, int), decimal> { [(Squat, 1)] = 112.5m }));
        Assert.Single(Attempts([wod], records, new Dictionary<(Guid, int), decimal> { [(Squat, 3)] = 200m }));
    }

    // ADR 0064: the largest expected gain in % first, which replaced the newest set first of ADR 0060.
    [Fact]
    public void The_lifts_come_with_the_largest_expected_gain_first_then_the_newest_set()
    {
        var sessions = new[] { Wod(PartType.Amrap, Today.AddDays(-5), Squat, "5", "100"), Wod(PartType.Amrap, Today.AddDays(-1), Deadlift, "5", "100") };

        var byGain = PrsToAttempt.Of(sessions, [Record(Squat, 1, 60), Record(Deadlift, 1, 100)], Lifts, Today);
        var onATie = PrsToAttempt.Of(sessions, [Record(Squat, 1, 60), Record(Deadlift, 1, 60)], Lifts, Today);

        Assert.Equal([Squat, Deadlift], byGain.Select(l => l.LiftId));
        Assert.Equal([Deadlift, Squat], onATie.Select(l => l.LiftId));
    }

    [Fact]
    public void The_best_rep_count_of_a_lift_is_its_largest_expected_gain()
    {
        var lift = Assert.Single(PrsToAttempt.Of([Wod(PartType.ForTime, Today.AddDays(-1), Deadlift, "5", "100")], [Record(Deadlift, 1, 110), Record(Deadlift, 3, 95)], Lifts, Today));

        Assert.Equal(3, lift.Best.Reps);
        Assert.Equal(105m / 95m - 1, lift.Best.Gain);
    }
}
