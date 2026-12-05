namespace Chalker.Domain.Tests;

public class AthleteTests
{
    [Theory]
    [InlineData("Enzo Muzart", "enzo", "Enzo Muzart")]
    [InlineData(null, "enzo", "enzo")]
    [InlineData("  ", "enzo", "enzo")]
    [InlineData(null, null, "the-subject")]
    public void The_display_name_is_the_name_then_the_username(string? name, string? username, string expected) =>
        Assert.Equal(expected, Athlete.ChooseDisplayName(name, username, "the-subject"));

    [Fact]
    public void A_long_display_name_is_cut_to_the_column_length()
    {
        var athlete = Athlete.FirstSignIn("iss", "sub", new string('x', 300), DateTimeOffset.UnixEpoch);

        Assert.Equal(Athlete.DisplayNameMaxLength, athlete.DisplayName.Length);
    }
}
