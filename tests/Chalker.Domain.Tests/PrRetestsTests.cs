namespace Chalker.Domain.Tests;

// #614, ADR 0048: the lifts worth retesting.
public class PrRetestsTests
{
    private static readonly DateOnly Today = new(2026, 12, 17);
    private static readonly DateOnly Old = Today.AddDays(-100);
    private static readonly Guid Squat = Guid.NewGuid();
    private static readonly Guid Deadlift = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    private static RepMaxRecord Record(Guid lift, int reps, decimal load, DateOnly on) =>
        RepMaxRecord.Create(lift, RepMaxInput.Validate(reps, load.ToString(System.Globalization.CultureInfo.InvariantCulture), on, null, on).Value!, Now);

    private static PrRetests.Training Force(Guid lift, DateOnly on) => new(Guid.NewGuid(), on, lift, false);

    private static PrRetests.Training Renfo(Guid lift, DateOnly on) => new(Guid.NewGuid(), on, lift, true);

    private static PrRetests.Training[] ThreeForce(Guid lift, DateOnly after) => [Force(lift, after.AddDays(1)), Force(lift, after.AddDays(2)), Force(lift, after.AddDays(3))];

    [Fact]
    public void A_PR_of_83_days_is_too_young_and_one_of_84_days_is_a_candidate()
    {
        var young = Record(Squat, 5, 100, Today.AddDays(-83));
        var old = Record(Deadlift, 5, 100, Today.AddDays(-84));

        var candidates = PrRetests.Of([young, old], [.. ThreeForce(Squat, young.PerformedOn), .. ThreeForce(Deadlift, old.PerformedOn)], Today);

        Assert.Equal(Deadlift, Assert.Single(candidates).LiftId);
    }

    [Fact]
    public void Three_Force_sessions_after_the_PR_are_needed_two_are_not_enough()
    {
        var pr = Record(Squat, 1, 100, Old);

        Assert.Empty(PrRetests.Of([pr], ThreeForce(Squat, Old).Take(2), Today));
        Assert.Single(PrRetests.Of([pr], ThreeForce(Squat, Old), Today));
    }

    [Fact]
    public void Two_parts_of_one_session_count_as_one_session()
    {
        var pr = Record(Squat, 1, 100, Old);
        var session = Guid.NewGuid();

        var candidates = PrRetests.Of([pr], [new(session, Old.AddDays(5), Squat, false), new(session, Old.AddDays(5), Squat, false), Force(Squat, Old.AddDays(9))], Today);

        Assert.Empty(candidates);
    }

    [Fact]
    public void A_session_on_the_date_of_the_PR_or_before_it_is_not_counted()
    {
        var pr = Record(Squat, 1, 100, Old);

        var candidates = PrRetests.Of([pr], [Force(Squat, Old), Force(Squat, Old.AddDays(-4)), Force(Squat, Old.AddDays(1)), Force(Squat, Old.AddDays(2))], Today);

        Assert.Empty(candidates);
    }

    [Fact]
    public void A_done_Renfo_alone_is_enough_but_not_on_the_date_of_the_PR()
    {
        var pr = Record(Squat, 3, 100, Old);

        Assert.Empty(PrRetests.Of([pr], [Renfo(Squat, Old)], Today));
        Assert.Equal(Old.AddDays(10), Assert.Single(PrRetests.Of([pr], [Renfo(Squat, Old.AddDays(10))], Today)).LastTrained);
    }

    [Fact]
    public void Another_lift_trained_does_not_count()
    {
        Assert.Empty(PrRetests.Of([Record(Squat, 1, 100, Old)], [.. ThreeForce(Deadlift, Old), Renfo(Deadlift, Old.AddDays(3))], Today));
    }

    [Fact]
    public void The_PR_is_the_heaviest_record_of_the_lift_and_rep_count_so_a_recent_heavier_record_ends_the_candidacy()
    {
        var records = new[] { Record(Squat, 5, 100, Old), Record(Squat, 5, 105, Today.AddDays(-10)) };

        Assert.Empty(PrRetests.Of(records, ThreeForce(Squat, Old), Today));
    }

    [Fact]
    public void A_lift_with_no_record_is_not_a_candidate()
    {
        Assert.Empty(PrRetests.Of([], ThreeForce(Squat, Old), Today));
    }

    [Fact]
    public void The_candidates_come_by_last_training_then_oldest_PR_then_lowest_reps()
    {
        var records = new[]
        {
            Record(Squat, 5, 100, Today.AddDays(-200)),
            Record(Squat, 3, 110, Today.AddDays(-300)),
            Record(Squat, 1, 120, Today.AddDays(-300)),
            Record(Deadlift, 1, 150, Today.AddDays(-100)),
        };
        var trained = new[] { Renfo(Squat, Today.AddDays(-20)), Renfo(Deadlift, Today.AddDays(-2)) };

        var candidates = PrRetests.Of(records, trained, Today);

        Assert.Equal([(Deadlift, 1), (Squat, 1), (Squat, 3), (Squat, 5)], candidates.Select(c => (c.LiftId, c.Reps)));
    }
}
