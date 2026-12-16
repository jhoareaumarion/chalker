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
        var offered = AutomaticPrs.Create(session, session.Parts.OfType<StrengthPart>().Single().Sets.Single(), Now)!;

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

        offer.Set.DeclinePr();
        Assert.DoesNotContain(AutomaticPrs.Offers([session], records), o => o.Set.MovementId == Squat);
    }
}
