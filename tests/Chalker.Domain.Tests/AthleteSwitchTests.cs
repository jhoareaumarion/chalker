namespace Chalker.Domain.Tests;

// #1139. What a switch closes is in the Web tests of the command and of the pages.
public class AthleteSwitchTests
{
    private static readonly DateOnly Agreed = new(2027, 2, 15);

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(400, false)]
    public void An_agreed_day_closes_the_logbook_from_that_day_and_leaves_the_rest(int days, bool open)
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        Assert.True(athlete.MayChange(SiteChange.Logbook, Agreed.AddDays(days)));

        athlete.AgreeOnReadOnlyFrom(Agreed);

        Assert.Equal(open, athlete.MayChange(SiteChange.Logbook, Agreed.AddDays(days)));
        Assert.True(athlete.MayChange(SiteChange.OwnData, Agreed.AddDays(days)));
        Assert.Equal(LogbookPlace.Site, athlete.Logbook);
    }

    [Fact]
    public void An_athlete_created_by_the_app_never_had_a_logbook_on_the_site()
    {
        var athlete = Athlete.FirstInTheApp("iss", "sub", "A", DateTimeOffset.UnixEpoch);

        Assert.Equal(LogbookPlace.Never, athlete.Logbook);
        Assert.False(athlete.MayChange(SiteChange.Logbook, new DateOnly(1970, 1, 1)));
        Assert.False(athlete.MayChange(SiteChange.OwnData, new DateOnly(1970, 1, 1)));
        Assert.False(athlete.UndoSwitch(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Without_a_switch_there_is_nothing_to_undo()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);

        Assert.False(athlete.UndoSwitch(DateTimeOffset.UnixEpoch));
        Assert.Null(athlete.SwitchUndoneAt);
        Assert.Equal(0, athlete.SiteRevision);
    }

    // « Plus tard » three times, with 14 days between: the message then stays away.
    [Fact]
    public void The_invitation_starts_with_the_operator_and_gives_way_to_an_agreed_day()
    {
        var now = DateTimeOffset.UnixEpoch;
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", now);
        Assert.False(athlete.ShowsInvitation(now));

        athlete.InviteToTheApp(now);
        Assert.True(athlete.ShowsInvitation(now));

        athlete.AgreeOnReadOnlyFrom(Agreed);
        Assert.False(athlete.ShowsInvitation(now));
    }

    [Theory]
    [InlineData(-31, false)]
    [InlineData(-30, true)]
    [InlineData(-7, true)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    public void An_agreed_day_is_announced_from_30_days_before_until_it_comes(int days, bool announced)
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);
        Assert.False(athlete.AnnouncesReadOnly(Agreed.AddDays(days)));

        athlete.AgreeOnReadOnlyFrom(Agreed);

        Assert.Equal(announced, athlete.AnnouncesReadOnly(Agreed.AddDays(days)));
    }

    // #1141. What the row keeps, column by column, is in the Web tests of the command.
    [Fact]
    public void Without_a_logbook_of_the_site_in_the_app_there_is_nothing_to_delete()
    {
        var day = new DateOnly(2030, 1, 1);
        foreach (var athlete in new[] { Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch), Athlete.FirstInTheApp("iss", "sub", "A", DateTimeOffset.UnixEpoch) })
        {
            athlete.ChooseWeeklyTarget(3);

            Assert.False(athlete.MayDelete(day));
            Assert.False(athlete.DeleteFromSite(day, DateTimeOffset.UnixEpoch));
            Assert.Null(athlete.SiteDeletedAt);
            Assert.Equal((short?)3, athlete.WeeklyTarget);
        }
    }
}
