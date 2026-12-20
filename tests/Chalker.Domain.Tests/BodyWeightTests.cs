namespace Chalker.Domain.Tests;

// #828, ADR 0057: the height and the weights of an athlete.
public class BodyWeightTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 0, 30, 15, TimeSpan.FromHours(1));

    [Theory]
    [InlineData("74,5", 74.5)]
    [InlineData(" 74.5 ", 74.5)]
    [InlineData("20", 20)]
    [InlineData("300,0", 300)]
    public void A_weight_is_read_with_a_comma_or_a_point(string typed, double kg) => Assert.Equal((decimal)kg, BodyWeightInput.Read(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("19,9")]
    [InlineData("300,1")]
    [InlineData("74,55")]
    [InlineData("-74")]
    [InlineData("1e2")]
    [InlineData("lourd")]
    public void Anything_else_is_refused(string? typed) =>
        Assert.Equal([BodyWeightError.WeightInvalid], BodyWeightInput.Validate(typed, Today, Today).Errors);

    [Fact]
    public void The_date_is_required_and_never_in_the_future()
    {
        Assert.Equal([BodyWeightError.DateRequired], BodyWeightInput.Validate("70", null, Today).Errors);
        Assert.Equal([BodyWeightError.DateInFuture], BodyWeightInput.Validate("70", Today.AddDays(1), Today).Errors);
        Assert.Equal([BodyWeightError.WeightInvalid, BodyWeightError.DateRequired], BodyWeightInput.Validate("", null, Today).Errors);
    }

    [Fact]
    public void A_weight_of_today_takes_the_time_on_the_athletes_clock_and_one_of_a_past_day_has_none()
    {
        Assert.Equal(new TimeOnly(0, 30), BodyWeight.Typed(new(70, Today), Now).MeasuredAt);
        Assert.Null(BodyWeight.Typed(new(70, Today.AddDays(-1)), Now).MeasuredAt);
    }

    [Fact]
    public void A_correction_keeps_the_time_unless_the_day_changes()
    {
        var weight = BodyWeight.Typed(new(70, Today), Now);

        weight.Correct(new(71, Today), Now.AddHours(5));
        Assert.Equal((71m, new TimeOnly(0, 30)), (weight.WeightKg, weight.MeasuredAt));

        weight.Correct(new(71, Today.AddDays(-2)), Now);
        Assert.Null(weight.MeasuredAt);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    [InlineData(250, true)]
    [InlineData(251, false)]
    public void A_height_is_between_1_m_and_2_m_50(int cm, bool accepted)
    {
        var athlete = Athlete.FirstSignIn("issuer", "subject", "Name", Now);

        Assert.Equal(accepted, athlete.ChooseHeight(cm));
        Assert.Equal(accepted ? (short?)cm : null, athlete.HeightCm);
        Assert.True(athlete.ChooseHeight(null));
        Assert.Null(athlete.HeightCm);
    }
}
