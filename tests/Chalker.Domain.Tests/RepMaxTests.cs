namespace Chalker.Domain.Tests;

// #28 and ADR 0007: the record form's rules and the PR derivation.
public class RepMaxTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Guid BackSquat = Guid.NewGuid();
    private static DateTimeOffset _clock = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("100", "100")]
    [InlineData("97,5", "97.5")]
    [InlineData("97.5", "97.5")]
    [InlineData(" 102,25 ", "102.25")]
    [InlineData("0,01", "0.01")]
    [InlineData("500", "500")]
    public void A_load_with_a_comma_or_a_point_and_up_to_2_decimals_is_accepted(string load, string expected)
    {
        var (value, errors) = RepMaxInput.Validate(3, load, Today, null, Today);

        Assert.Empty(errors);
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value!.LoadKg);
    }

    [Theory]
    [InlineData("", RepMaxError.LoadRequired)]
    [InlineData("  ", RepMaxError.LoadRequired)]
    [InlineData("abc", RepMaxError.LoadNotANumber)]
    [InlineData("-5", RepMaxError.LoadNotANumber)]
    [InlineData("1e2", RepMaxError.LoadNotANumber)]
    [InlineData("97,5 kg", RepMaxError.LoadNotANumber)]
    [InlineData("0", RepMaxError.LoadOutOfRange)]
    [InlineData("0,00", RepMaxError.LoadOutOfRange)]
    [InlineData("500,01", RepMaxError.LoadOutOfRange)]
    [InlineData("975", RepMaxError.LoadOutOfRange)]
    [InlineData("97,125", RepMaxError.LoadTooPrecise)]
    public void A_load_outside_the_rules_is_refused(string load, RepMaxError expected)
    {
        var (value, errors) = RepMaxInput.Validate(3, load, Today, null, Today);

        Assert.Null(value);
        Assert.Equal([expected], errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    [InlineData(10)]
    public void Reps_other_than_1_3_or_5_are_refused(int? reps) =>
        Assert.Equal([RepMaxError.RepsRequired], RepMaxInput.Validate(reps, "100", Today, null, Today).Errors);

    [Fact]
    public void A_date_after_today_is_refused_and_today_is_accepted()
    {
        Assert.Equal([RepMaxError.DateInFuture], RepMaxInput.Validate(1, "100", Today.AddDays(1), null, Today).Errors);
        Assert.Equal([RepMaxError.DateRequired], RepMaxInput.Validate(1, "100", null, null, Today).Errors);
        Assert.Empty(RepMaxInput.Validate(1, "100", Today, null, Today).Errors);
    }

    [Fact]
    public void A_note_has_up_to_300_characters_and_an_empty_one_is_no_note()
    {
        Assert.Empty(RepMaxInput.Validate(1, "100", Today, new string('a', 300), Today).Errors);
        Assert.Equal([RepMaxError.NoteTooLong], RepMaxInput.Validate(1, "100", Today, new string('a', 301), Today).Errors);
        Assert.Null(RepMaxInput.Validate(1, "100", Today, "   ", Today).Value!.Note);
    }

    [Fact]
    public void Every_problem_is_reported_at_once() =>
        Assert.Equal(
            [RepMaxError.RepsRequired, RepMaxError.LoadOutOfRange, RepMaxError.DateInFuture],
            RepMaxInput.Validate(4, "975", Today.AddDays(1), null, Today).Errors);

    [Fact]
    public void A_first_record_is_a_new_PR_without_gain()
    {
        var first = Record(100, "2026-03-01");

        var outcome = PrRules.OnEntry(first, [first]);

        Assert.Equal(new EntryOutcome.NewPr(null), outcome);
    }

    [Fact]
    public void A_record_strictly_heavier_than_every_other_is_a_new_PR_over_the_previous_heaviest()
    {
        var heaviest = Record(95, "2026-10-02");
        var older = Record(90, "2026-05-15");
        var entered = Record(100, "2026-12-04");

        var outcome = Assert.IsType<EntryOutcome.NewPr>(PrRules.OnEntry(entered, [older, heaviest, entered]));

        Assert.Same(heaviest, outcome.Previous);
        Assert.Equal(5, entered.LoadKg - outcome.Previous!.LoadKg);
    }

    [Fact]
    public void A_backdated_record_heavier_than_all_others_is_a_new_PR_whatever_its_date()
    {
        var later = Record(95, "2026-10-02");
        var entered = Record(100, "2026-01-10");

        Assert.IsType<EntryOutcome.NewPr>(PrRules.OnEntry(entered, [later, entered]));
    }

    [Fact]
    public void A_lighter_record_is_not_a_PR_and_names_the_current_PR()
    {
        var current = Record(87.5m, "2026-09-18");
        var entered = Record(85, "2026-12-04");

        var outcome = PrRules.OnEntry(entered, [current, entered]);

        Assert.Equal(new EntryOutcome.NotPr(current, WasPrAtItsDate: false), outcome);
    }

    [Fact]
    public void A_backdated_record_that_was_a_PR_on_its_date_is_not_announced_but_is_a_past_PR()
    {
        var first = Record(95, "2025-12-12");
        var current = Record(105, "2026-11-14");
        var entered = Record(97.5m, "2026-02-15");

        var outcome = PrRules.OnEntry(entered, [first, current, entered]);

        Assert.Equal(new EntryOutcome.NotPr(current, WasPrAtItsDate: true), outcome);
    }

    [Fact]
    public void An_equal_load_is_not_a_new_PR_and_the_current_PR_stays_with_the_earlier_date()
    {
        var earlier = Record(100, "2026-03-07");
        var entered = Record(100, "2026-10-03");

        Assert.Equal(new EntryOutcome.EqualsCurrentPr(earlier), PrRules.OnEntry(entered, [earlier, entered]));

        var later = Record(100, "2026-10-03");
        var backdated = Record(100, "2026-03-07");
        Assert.Equal(new EntryOutcome.EqualsCurrentPr(backdated), PrRules.OnEntry(backdated, [later, backdated]));
    }

    [Fact]
    public void The_current_PR_is_the_heaviest_then_the_earliest_date_then_the_earliest_created()
    {
        var a = Record(100, "2026-03-07");
        var b = Record(100, "2026-03-07");
        var c = Record(100, "2026-02-01");
        var d = Record(90, "2026-01-01");

        Assert.Equal([c, a, b, d], PrRules.DisplayOrder([d, b, a, c]));
        Assert.Same(c, PrRules.CurrentPr([a, b, c, d]));
    }

    [Fact]
    public void PRs_at_their_date_carry_the_gain_over_the_preceding_one()
    {
        var first = Record(90, "2025-09-05");
        var second = Record(95, "2025-12-12");
        var lighter = Record(92.5m, "2026-01-30");
        var third = Record(97.5m, "2026-02-15");

        var prs = PrRules.PrsAtTheirDate([third, lighter, second, first]);

        Assert.Equal(new Dictionary<Guid, decimal?> { [first.Id] = null, [second.Id] = 5, [third.Id] = 2.5m }, prs);
    }

    private static RepMaxRecord Record(decimal load, string date)
    {
        _clock = _clock.AddSeconds(1);
        var (input, errors) = RepMaxInput.Validate(3, load.ToString(System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), null, Today);
        Assert.Empty(errors);
        return RepMaxRecord.Create(BackSquat, input!, _clock);
    }
}
