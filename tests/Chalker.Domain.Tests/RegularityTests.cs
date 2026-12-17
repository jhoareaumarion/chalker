namespace Chalker.Domain.Tests;

// #613, ADR 0048: the Régularité block.
public class RegularityTests
{
    // A Wednesday; its week runs from Monday 2026-12-14 to Sunday 2026-12-20.
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static DateOnly Monday(int weeksAgo) => new DateOnly(2026, 12, 14).AddDays(-7 * weeksAgo);

    [Fact]
    public void The_week_runs_from_Monday_to_Sunday()
    {
        Assert.Equal(new DateOnly(2026, 12, 14), Regularity.MondayOf(new DateOnly(2026, 12, 14)));
        Assert.Equal(new DateOnly(2026, 12, 14), Regularity.MondayOf(new DateOnly(2026, 12, 20)));
        Assert.Equal(new DateOnly(2026, 12, 21), Regularity.MondayOf(new DateOnly(2026, 12, 21)));
    }

    [Fact]
    public void This_week_counts_from_Monday_and_Sunday_belongs_to_the_week_before()
    {
        DateOnly[] done = [Monday(1).AddDays(6), Monday(0), Today];

        var block = Regularity.Of(done, Today, null);

        Assert.Equal(2, block.ThisWeek);
        Assert.Equal([true], block.Weeks);
    }

    [Fact]
    public void A_missed_week_inside_the_window_lowers_the_count_by_one_and_resets_nothing()
    {
        // 8 complete weeks since the first session, the fifth week back with none.
        var done = Enumerable.Range(1, 8).Where(w => w != 5).Select(w => Monday(w)).ToList();

        var block = Regularity.Of(done, Today, null);

        Assert.Equal(8, block.Weeks.Count);
        Assert.Equal(7, block.Met);
        Assert.False(block.Weeks[3]);
        Assert.True(block.Weeks[7]);
    }

    [Fact]
    public void The_window_is_the_eight_complete_weeks_before_this_one()
    {
        var done = Enumerable.Range(0, 12).Select(w => Monday(w)).ToList();

        var block = Regularity.Of(done, Today, null);

        Assert.Equal(8, block.Weeks.Count);
        Assert.Equal(8, block.Met);
    }

    [Fact]
    public void With_fewer_than_eight_complete_weeks_it_counts_over_the_weeks_there_are()
    {
        // First session three weeks back, none in the middle week.
        var done = new[] { Monday(3).AddDays(2), Monday(1) };

        var block = Regularity.Of(done, Today, null);

        Assert.Equal([true, false, true], block.Weeks);
    }

    [Fact]
    public void In_the_first_week_there_is_no_complete_week_and_the_line_is_left_out()
    {
        var block = Regularity.Of([Monday(0).AddDays(1)], Today, 3);

        Assert.Empty(block.Weeks);
        Assert.Equal(1, block.ThisWeek);
    }

    [Fact]
    public void With_a_target_a_week_is_met_at_the_target_and_not_below()
    {
        var done = new[] { Monday(2), Monday(2).AddDays(1), Monday(2).AddDays(2), Monday(1), Monday(1).AddDays(1), Monday(0) };

        var block = Regularity.Of(done, Today, 3);

        Assert.Equal([true, false], block.Weeks);
        Assert.False(block.TargetReached);
        Assert.True(Regularity.Of([Monday(0), Monday(0).AddDays(1), Today], Today, 3).TargetReached);
    }

    [Fact]
    public void A_target_is_never_reached_without_one()
    {
        Assert.False(Regularity.Of([Today], Today, null).TargetReached);
    }

    [Fact]
    public void The_first_done_session_given_apart_starts_the_window_when_its_date_is_older_than_the_dates_read()
    {
        var block = Regularity.Of([Monday(1)], Today, null, firstDone: Monday(12));

        Assert.Equal(8, block.Weeks.Count);
        Assert.Equal(1, block.Met);
    }
}
