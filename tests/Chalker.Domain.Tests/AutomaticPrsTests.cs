namespace Chalker.Domain.Tests;

// #545, ADR 0045: a Force set heavier than the PR becomes a record by itself.
public class AutomaticPrsTests
{
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly Guid Deadlift = Guid.NewGuid();
    private static readonly DateTime Day = new(2026, 12, 10, 18, 0, 0);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static Session Force(params (Guid Lift, string Reps, string Load, bool Warmup)[] sets)
    {
        var lifts = sets.Select(s => s.Lift).Distinct().ToList();
        var part = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [.. lifts.Select(l => (Guid?)l)],
            Sets: [.. sets.Select(s => new SetFields(s.Reps, s.Load, lifts.IndexOf(s.Lift), s.Warmup))]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1));
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    private static RepMaxRecord Record(Guid lift, int reps, decimal load, DateOnly on, Guid? session = null) =>
        RepMaxRecord.Create(lift, RepMaxInput.Validate(reps, load.ToString(System.Globalization.CultureInfo.InvariantCulture), on, null, on).Value!, Now, session);

    [Fact]
    public void Only_a_record_saved_with_its_session_is_celebrated_not_one_added_from_an_offer_or_typed_by_hand()
    {
        var session = Force((Squat, "1", "120", false));

        var saved = AutomaticPrs.Apply(session, [], Now).Added.Single();
        var offered = AutomaticPrs.Create(session, AutomaticPrs.Offers([session], []).Single().Set, Now)!;

        Assert.Null(saved.NotifiedAt);
        Assert.Equal(Now, offered.NotifiedAt);
        Assert.Equal(Now, Record(Squat, 1, 100, new(2026, 11, 1)).NotifiedAt);
    }

    [Fact]
    public void The_heaviest_set_heavier_than_the_PR_is_recorded_for_each_lift_and_rep_count()
    {
        var session = Force((Squat, "3", "100", false), (Squat, "3", "105", false), (Squat, "1", "120", false), (Deadlift, "5", "140", false));
        var before = new[] { Record(Squat, 3, 102.5m, new(2026, 11, 1)) };

        var outcome = AutomaticPrs.Apply(session, before, Now);

        Assert.Equal([(Squat, 3, 105m), (Squat, 1, 120m), (Deadlift, 5, 140m)], outcome.Added.Select(r => (r.MovementId, (int)r.Reps, r.LoadKg)));
        Assert.All(outcome.Added, r => Assert.Equal((session.Id, session.PerformedOn), (r.SessionId, r.PerformedOn)));
        Assert.Empty(outcome.Removed);
    }

    [Fact]
    public void A_set_equal_to_the_PR_a_warm_up_and_a_rep_count_other_than_1_3_5_record_nothing()
    {
        var session = Force((Squat, "3", "100", false), (Squat, "1", "200", true), (Squat, "2", "150", false), (Deadlift, "10", "100", false));

        var outcome = AutomaticPrs.Apply(session, [Record(Squat, 3, 100, new(2026, 11, 1))], Now);

        Assert.Empty(outcome.Added);
    }

    [Fact]
    public void Only_the_records_on_or_before_the_session_date_are_the_PR_to_beat()
    {
        var session = Force((Squat, "1", "100", false));

        var outcome = AutomaticPrs.Apply(session, [Record(Squat, 1, 110, new(2026, 12, 20))], Now);

        Assert.Single(outcome.Added);
    }

    [Fact]
    public void A_plan_records_nothing()
    {
        var plan = SessionRunTests.Plan(new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [Squat], Sets: [new("1", "100")]));

        Assert.Empty(AutomaticPrs.Apply(plan, [], Now).Added);
    }

    [Fact]
    public void Saving_again_removes_a_linked_record_no_set_supports_and_keeps_one_a_set_still_reaches()
    {
        var session = Force((Squat, "1", "105", false), (Deadlift, "1", "150", false));
        var gone = Record(Squat, 1, 107.5m, new(2026, 12, 10), session.Id);
        var kept = Record(Deadlift, 1, 150, new(2026, 12, 10), session.Id);
        var byHand = Record(Squat, 3, 130, new(2026, 12, 10));

        var outcome = AutomaticPrs.Apply(session, [gone, kept, byHand], Now);

        Assert.Equal([gone], outcome.Removed);
        Assert.Equal([(Squat, 1, 105m)], outcome.Added.Select(r => (r.MovementId, (int)r.Reps, r.LoadKg)));
    }

    [Fact]
    public void The_set_that_is_the_current_PR_is_marked_and_the_mark_leaves_when_a_later_record_beats_it()
    {
        var session = Force((Squat, "1", "100", false), (Squat, "1", "105", false), (Squat, "1", "105", false));
        var linked = Record(Squat, 1, 105, new(2026, 12, 10), session.Id);
        var sets = session.Parts.OfType<StrengthPart>().Single().Sets.OrderBy(s => s.Position).ToList();

        Assert.Equal([sets[1].Id], AutomaticPrs.Marked(session, [linked]));
        Assert.Empty(AutomaticPrs.Marked(session, [linked, Record(Squat, 1, 110, new(2026, 12, 20))]));
        Assert.Empty(AutomaticPrs.Marked(session, [Record(Squat, 1, 105, new(2026, 12, 10))]));
    }

    [Fact]
    public void An_older_session_offers_its_heaviest_undeclined_set_that_beat_the_PR_of_its_date()
    {
        var session = Force((Squat, "3", "100", false), (Squat, "3", "105", false), (Deadlift, "1", "150", false));
        var records = new[] { Record(Squat, 3, 100, new(2026, 12, 1)), Record(Deadlift, 1, 160, new(2026, 12, 20)) };

        var offers = AutomaticPrs.Offers([session], records);

        var offer = Assert.Single(offers, o => o.Set.MovementId == Squat);
        Assert.Equal((105m, 100m), (offer.Set.LoadKg, offer.PrAtDate));
        Assert.Single(offers, o => o.Set.MovementId == Deadlift);

        offer.Set.Decline();
        Assert.DoesNotContain(AutomaticPrs.Offers([session], records), o => o.Set.MovementId == Squat);
    }

    // #873, ADR 0060: a Renfo set of a lift becomes a record at its rep count; a WOD line never does.
    private static readonly IReadOnlySet<Guid> Lifts = new HashSet<Guid> { Squat, Deadlift };

    private static Session Part(PartType type, params (Guid Movement, string Reps, string Kg, bool Warmup, bool Pair)[] sets)
    {
        var part = new PartFields(type, null, CapMinutes: type == PartType.ForTime ? "10" : null, DurationMinutes: type == PartType.Amrap ? "10" : null, Times: type == PartType.Accessory ? "1" : null,
            Rounds: type == PartType.Amrap ? "5" : null, ExtraReps: type == PartType.Amrap ? "0" : null,
            Outcome: type == PartType.ForTime ? ForTimeOutcome.Finished : null, TimeMinutes: type == PartType.ForTime ? "8" : null, TimeSeconds: type == PartType.ForTime ? "0" : null,
            IntervalSeconds: type == PartType.Emom ? "60" : null, IntervalCount: type == PartType.Emom ? "10" : null, TotalReps: type == PartType.Emom ? "50" : null,
            Movements: [.. sets.Select(s => new LineFields(s.Movement, s.Reps, [new QuantityFields("kg", s.Kg, Pair: s.Pair)], Warmup: s.Warmup))]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1));
        Assert.Empty(errors);
        return Session.Create(input!, Now);
    }

    [Fact]
    public void A_Renfo_set_of_a_lift_at_1_3_or_5_reps_is_recorded_as_a_Force_set_is()
    {
        var session = Part(PartType.Accessory, (Deadlift, "5", "100", false, false), (Squat, "3", "80", false, false));

        var outcome = AutomaticPrs.Apply(session, [], Now, Lifts);

        Assert.Equal([(Deadlift, 5, 100m), (Squat, 3, 80m)], outcome.Added.Select(r => (r.MovementId, (int)r.Reps, r.LoadKg)).OrderBy(x => x.Item1 == Deadlift ? 0 : 1));
        Assert.All(outcome.Added, r => Assert.Equal((session.Id, session.PerformedOn), (r.SessionId, r.PerformedOn)));
    }

    [Fact]
    public void A_Renfo_set_must_beat_the_PR_and_competes_with_the_Force_sets_of_the_session()
    {
        var renfo = Part(PartType.Accessory, (Deadlift, "5", "100", false, false));
        Assert.Empty(AutomaticPrs.Apply(renfo, [Record(Deadlift, 5, 100, new(2026, 12, 1))], Now, Lifts).Added);
        Assert.Single(AutomaticPrs.Apply(renfo, [Record(Deadlift, 5, 95, new(2026, 12, 1))], Now, Lifts).Added);

        var mixed = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [Deadlift], Sets: [new("5", "110")]);
        var accessory = new PartFields(PartType.Accessory, null, Times: "1", Movements: [new LineFields(Deadlift, "5", [new QuantityFields("kg", "100")])]);
        var (input, errors) = SessionInput.Validate(Day, null, [mixed, accessory], Day.AddHours(1));
        Assert.Empty(errors);
        Assert.Equal(110m, Assert.Single(AutomaticPrs.Apply(Session.Create(input!, Now), [], Now, Lifts).Added).LoadKg);
    }

    [Theory]
    [InlineData(PartType.Amrap)]
    [InlineData(PartType.ForTime)]
    [InlineData(PartType.Emom)]
    public void A_WOD_set_never_creates_a_record_whatever_its_reps_and_load(PartType type)
    {
        var session = Part(type, (Deadlift, "5", "100", false, false), (Squat, "1", "150", false, false));

        Assert.Empty(AutomaticPrs.Apply(session, [], Now, Lifts).Added);
        Assert.Empty(AutomaticPrs.Offers([session], [], Lifts));
    }

    [Fact]
    public void A_Renfo_warm_up_a_pair_a_rep_count_other_than_1_3_5_a_movement_that_is_not_a_lift_and_a_plan_record_nothing()
    {
        var other = Guid.NewGuid();
        var session = Part(PartType.Accessory, (Deadlift, "5", "100", true, false), (Squat, "5", "60", false, true), (Squat, "4", "100", false, false), (other, "5", "100", false, false));

        Assert.Empty(AutomaticPrs.Apply(session, [], Now, Lifts).Added);
        Assert.Empty(AutomaticPrs.Offers([session], [], Lifts));
    }

    [Fact]
    public void A_Renfo_set_without_a_load_in_kg_records_nothing()
    {
        var part = new PartFields(PartType.Accessory, null, Times: "1", Movements: [new LineFields(Deadlift, "5", [])]);
        var (input, errors) = SessionInput.Validate(Day, null, [part], Day.AddHours(1));
        Assert.Empty(errors);

        Assert.Empty(AutomaticPrs.Apply(Session.Create(input!, Now), [], Now, Lifts).Added);
    }

    [Fact]
    public void Saving_a_Renfo_again_keeps_the_record_while_a_set_reaches_it_and_removes_it_otherwise()
    {
        var session = Part(PartType.Accessory, (Deadlift, "5", "100", false, false));
        var linked = AutomaticPrs.Apply(session, [], Now, Lifts).Added.Single();

        Assert.Empty(AutomaticPrs.Apply(session, [linked], Now, Lifts).Removed);
        var lighter = Part(PartType.Accessory, (Deadlift, "5", "90", false, false));
        var sameSession = RepMaxRecord.Create(Deadlift, RepMaxInput.Validate(5, "100", lighter.PerformedOn, null, lighter.PerformedOn).Value!, Now, lighter.Id);
        Assert.Equal([sameSession], AutomaticPrs.Apply(lighter, [sameSession], Now, Lifts).Removed);
    }

    [Fact]
    public void An_older_Renfo_set_is_offered_until_declined_and_the_set_is_marked_PR_once_recorded()
    {
        var session = Part(PartType.Accessory, (Deadlift, "5", "100", false, false), (Deadlift, "5", "100", false, false));
        var line = session.Parts.Single().Movements;

        var offer = Assert.Single(AutomaticPrs.Offers([session], [], Lifts));
        Assert.Equal(line[0].Id, offer.Set.Id);

        var linked = AutomaticPrs.Apply(session, [], Now, Lifts).Added.Single();
        Assert.Equal([line[0].Id], AutomaticPrs.Marked(session, [linked], Lifts));

        offer.Set.Decline();
        Assert.True(line[0].PrDeclined);
        Assert.DoesNotContain(AutomaticPrs.Offers([session], [], Lifts), o => o.Set.Id == line[0].Id);
    }
}
