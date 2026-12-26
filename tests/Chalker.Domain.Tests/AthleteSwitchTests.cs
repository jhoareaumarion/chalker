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
    public void Without_a_switch_there_is_nothing_to_undo()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", "A", DateTimeOffset.UnixEpoch);

        Assert.False(athlete.UndoSwitch(DateTimeOffset.UnixEpoch));
        Assert.Null(athlete.SwitchUndoneAt);
        Assert.Equal(0, athlete.SiteRevision);
    }
}
