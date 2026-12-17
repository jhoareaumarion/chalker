using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #646, ADR 0049: a plan may hold a WOD, whose score is asked once the session's date and time are past.
public class PlannedWodInputTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 18, 30, 0);

    private static readonly DateTime Tomorrow = new(2026, 12, 18, 0, 0, 0);

    private static readonly Guid Burpee = Guid.NewGuid();

    private static PartFields Amrap(string? rounds = null, string? extra = null, string? lastRound = null) =>
        new(PartType.Amrap, null, DurationMinutes: "14", Rounds: rounds, ExtraReps: extra, Movements: [new(Burpee, "10", LastRound: lastRound)]);

    private static PartFields ForTime(ForTimeOutcome? outcome = null, string? minutes = null, string? repsAtCap = null) =>
        new(PartType.ForTime, "21-15-9", CapMinutes: "12", Outcome: outcome, TimeMinutes: minutes, RepsAtCap: repsAtCap);

    private static PartFields Emom(string? total = null) =>
        new(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", Movements: [new(Burpee, "10")], TotalReps: total);

    [Fact]
    public void A_wod_dated_later_without_a_score_is_saved_as_a_plan_with_its_prescription_and_no_score()
    {
        var (value, errors) = SessionInput.Validate(Tomorrow, null, [Amrap(), ForTime(ForTimeOutcome.Finished), Emom()], Now, canPlan: true);

        Assert.Empty(errors);
        Assert.True(value!.Planned);
        var amrap = Assert.IsType<AmrapPart>(value.Parts[0]);
        Assert.Equal((840, (int?)null, (int?)null, (int[]?)null), (amrap.DurationSeconds, amrap.Rounds, amrap.ExtraReps, amrap.LastRoundReps));
        Assert.Single(amrap.Movements);
        var forTime = Assert.IsType<ForTimePart>(value.Parts[1]);
        Assert.Equal((720, (ForTimeOutcome?)null, (int?)null, (int?)null), (forTime.TimeCapSeconds, forTime.Outcome, forTime.TimeSeconds, forTime.RepsAtCap));
        var emom = Assert.IsType<EmomPart>(value.Parts[2]);
        Assert.Equal((60, 10, (int?)null), (emom.IntervalSeconds, emom.IntervalCount, emom.TotalReps));
    }

    [Fact]
    public void The_plan_form_saves_a_wod_without_a_score_too_and_the_0_an_amrap_starts_with_is_none()
    {
        var (value, errors) = SessionInput.Validate(Tomorrow, null, [Amrap("0", "0", "0")], Now, planned: true);

        Assert.Empty(errors);
        Assert.Null(Assert.IsType<AmrapPart>(Assert.Single(value!.Parts)).Rounds);
    }

    [Theory]
    [InlineData("3", null, null)]
    [InlineData(null, "4", null)]
    [InlineData("02", "0", null)]
    [InlineData(null, null, "5")]
    public void An_amrap_score_typed_for_later_is_refused_on_its_field(string? rounds, string? extra, string? lastRound)
    {
        var (value, errors) = SessionInput.Validate(Tomorrow, null, [Amrap(rounds, extra, lastRound)], Now, canPlan: true);

        Assert.Null(value);
        Assert.Equal([new FormError(0, SessionError.ScoreTooEarly)], errors);
    }

    [Theory]
    [InlineData(ForTimeOutcome.Finished, "5", null)]
    [InlineData(ForTimeOutcome.Capped, null, "40")]
    public void A_for_time_result_typed_for_later_is_refused_but_its_outcome_alone_is_no_score(ForTimeOutcome outcome, string? minutes, string? repsAtCap)
    {
        Assert.Equal([new FormError(0, SessionError.OutcomeTooEarly)], SessionInput.Validate(Tomorrow, null, [ForTime(outcome, minutes, repsAtCap)], Now, canPlan: true).Errors);
        Assert.Empty(SessionInput.Validate(Tomorrow, null, [ForTime(outcome)], Now, canPlan: true).Errors);
    }

    [Fact]
    public void An_emom_result_other_than_the_sum_of_its_sets_is_refused_for_later_but_the_sum_it_starts_with_is_not()
    {
        Assert.Equal([new FormError(0, SessionError.ResultTooEarly)], SessionInput.Validate(Tomorrow, null, [Emom("90")], Now, canPlan: true).Errors);

        var (value, errors) = SessionInput.Validate(Tomorrow, null, [Emom("10")], Now, canPlan: true);

        Assert.Empty(errors);
        Assert.Null(Assert.IsType<EmomPart>(Assert.Single(value!.Parts)).TotalReps);
    }

    [Fact]
    public void A_session_whose_date_and_time_are_past_requires_the_score_of_every_wod_part()
    {
        var (value, errors) = SessionInput.Validate(Now, null, [Amrap(), ForTime(), new PartFields(PartType.Emom, "x", IntervalSeconds: "60", IntervalCount: "10")], Now, canPlan: true);

        Assert.Null(value);
        Assert.Equal(
            [new FormError(0, SessionError.ScoreRequired), new FormError(1, SessionError.OutcomeRequired), new FormError(2, SessionError.ResultRequired)],
            errors);
    }

    [Fact]
    public void Validated_with_its_score_the_session_is_done_with_it()
    {
        var (value, errors) = SessionInput.Validate(Now.AddHours(-1), null, [Amrap("5", "3"), ForTime(ForTimeOutcome.Capped, repsAtCap: "40"), Emom()], Now, canPlan: true);

        Assert.Empty(errors);
        Assert.False(value!.Planned);
        Assert.Equal(((int?)5, (int?)3), (((AmrapPart)value.Parts[0]).Rounds, ((AmrapPart)value.Parts[0]).ExtraReps));
        Assert.Equal(((ForTimeOutcome?)ForTimeOutcome.Capped, (int?)40), (((ForTimePart)value.Parts[1]).Outcome, ((ForTimePart)value.Parts[1]).RepsAtCap));
        Assert.Equal(10, ((EmomPart)value.Parts[2]).TotalReps);
    }

    [Fact]
    public void A_plan_of_libre_is_to_come_while_another_plan_may_be_dated_earlier_today()
    {
        Assert.Equal([new FormError(null, SessionError.PlanNotAhead)], SessionInput.Validate(Now.AddMinutes(-30), null, [Amrap()], Now, planned: true, ahead: true).Errors);
        Assert.Equal([new FormError(null, SessionError.PlanNotAhead)], SessionInput.Validate(Now, null, [Amrap()], Now, planned: true, ahead: true).Errors);
        Assert.Empty(SessionInput.Validate(Now.AddMinutes(1), null, [Amrap()], Now, planned: true, ahead: true).Errors);
        Assert.Empty(SessionInput.Validate(Now.AddMinutes(-30), null, [Amrap()], Now, planned: true).Errors);
    }
}
