using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #26 and #31: the rules of the session form.
public class SessionInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Validate(params PartFields[] parts) =>
        SessionInput.Validate(Today, null, parts, Today);

    private static PartFields FreeForm(string? description) => new(PartType.FreeForm, description);

    private static PartFields Amrap(string? minutes = "12", string? seconds = "00", string? rounds = "5", string? reps = "12", string? description = "10 pull-ups") =>
        new(PartType.Amrap, description, minutes, seconds, rounds, reps);

    [Fact]
    public void Valid_input_keeps_line_breaks_as_typed_and_blank_optional_fields_become_null()
    {
        var (value, errors) = SessionInput.Validate(Today, "\r\n", [FreeForm("21-15-9\r\nThrusters\r\n\r\nPull-ups")], Today);

        Assert.Empty(errors);
        Assert.Null(value!.Notes);
        Assert.Equal("21-15-9\nThrusters\n\nPull-ups", Assert.IsType<FreeFormPart>(Assert.Single(value.Parts)).Description);
    }

    [Fact]
    public void A_line_break_counts_as_one_character()
    {
        var (value, errors) = Validate(FreeForm(string.Join("\r\n", Enumerable.Repeat("x", 1000))));

        Assert.Empty(errors);
        Assert.Equal(1999, value!.Parts[0].Description!.Length);
    }

    [Theory]
    [InlineData(null, SessionError.DateRequired)]
    [InlineData("2026-12-06", SessionError.DateInFuture)]
    public void The_date_is_required_and_not_after_today(string? date, SessionError expected)
    {
        var (_, errors) = SessionInput.Validate(date is null ? null : DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture), null, [FreeForm("Run")], Today);

        Assert.Equal([new FormError(null, expected)], errors);
    }

    // #257: where a plan is allowed, a time to come makes one; anything else stays as it was.
    [Theory]
    [InlineData("2026-12-05T18:30", true, false)]
    [InlineData("2026-12-05T18:31", true, true)]
    [InlineData("2026-12-05T18:31", false, null)]
    public void A_time_to_come_plans_the_session_where_that_is_allowed(string performed, bool canPlan, bool? planned)
    {
        var at = DateTime.Parse(performed, System.Globalization.CultureInfo.InvariantCulture);

        var (value, _) = SessionInput.Validate(at, null, [FreeForm("Run")], Today, canPlan: canPlan);

        Assert.Equal(planned, value?.Planned);
    }

    // #122: the time counts in "not in the future"; the minute of now is accepted.
    [Theory]
    [InlineData("2026-12-05T18:30", false, true)]
    [InlineData("2026-12-05T18:31", false, false)]
    [InlineData("2026-12-05T23:00", true, true)]
    [InlineData("2026-12-05T00:00", true, true)]
    [InlineData("2026-12-04T23:59", true, false)]
    public void A_done_session_is_not_later_than_now_and_a_plan_not_before_today(string performed, bool planned, bool accepted)
    {
        var at = DateTime.Parse(performed, System.Globalization.CultureInfo.InvariantCulture);

        var (value, _) = SessionInput.Validate(at, null, [FreeForm("Run")], Today, planned);

        Assert.Equal(accepted, value is not null);
        if (value is not null)
        {
            Assert.Equal(at, value.PerformedOn.ToDateTime(value.PerformedAt));
        }
    }

    [Fact]
    public void Lengths_are_checked_at_their_limits()
    {
        Assert.Empty(SessionInput.Validate(Today, new string('n', 2000), [FreeForm(new string('d', 2000))], Today).Errors);

        // #79: in the order of the form, the parts then the notes.
        Assert.Equal(
            [new FormError(0, SessionError.DescriptionTooLong), new(null, SessionError.NotesTooLong)],
            SessionInput.Validate(Today, new string('n', 2001), [FreeForm(new string('d', 2001))], Today).Errors);
        Assert.Equal([new FormError(0, SessionError.DescriptionRequired)], Validate(FreeForm(" \n ")).Errors);
    }

    [Fact]
    public void A_session_has_one_to_ten_parts()
    {
        Assert.Equal([new FormError(null, SessionError.PartCountInvalid)], Validate().Errors);
        Assert.Equal([new FormError(null, SessionError.PartCountInvalid)], Validate([.. Enumerable.Repeat(FreeForm("Run"), 11)]).Errors);
        Assert.Equal(10, Validate([.. Enumerable.Repeat(FreeForm("Run"), 10)]).Value!.Parts.Count);
    }

    // #78: a new part starts with no type; it cannot be saved until one is chosen, whatever else was typed.
    [Fact]
    public void A_part_without_a_type_is_refused()
    {
        var (value, errors) = Validate(FreeForm("Run"), new PartFields(null, "21-15-9", Rounds: "abc"));

        Assert.Null(value);
        Assert.Equal([new FormError(1, SessionError.TypeRequired)], errors);
    }

    [Fact]
    public void A_new_session_places_its_parts_in_order()
    {
        var (value, _) = Validate(FreeForm("Run"));

        var session = Session.Create(value!, DateTimeOffset.UnixEpoch);

        var part = Assert.IsType<FreeFormPart>(Assert.Single(session.Parts));
        Assert.Equal((0, session.Id, PartSource.Manual), (part.Position, part.SessionId, part.SourceKind));
        Assert.Null(part.SourceText);
        Assert.NotEqual(Guid.Empty, part.Id);
        Assert.Equal(session.CreatedAt, session.UpdatedAt);
    }

    // #462, ADR 0041: a part read from a photo keeps the block's text as read, apart from what the athlete edited.
    [Fact]
    public void A_part_read_from_a_photo_keeps_the_text_read_whatever_its_description()
    {
        var (value, _) = Validate(FreeForm("Edited") with { SourceText = "AMRAP 12'\r\n10 pull-ups" }, FreeForm("By hand"));

        Assert.Equal(
            [(PartSource.Image, "AMRAP 12'\n10 pull-ups", "Edited"), (PartSource.Manual, null, "By hand")],
            value!.Parts.Select(p => (p.SourceKind, p.SourceText, p.Description)));
    }

    [Theory]
    [InlineData(" \r\n ")]
    [InlineData(null)]
    public void A_blank_source_text_leaves_the_part_manual(string? text)
    {
        var part = Assert.Single(Validate(FreeForm("Run") with { SourceText = text }).Value!.Parts);

        Assert.Equal((PartSource.Manual, null), (part.SourceKind, part.SourceText));
    }

    [Fact]
    public void A_source_text_longer_than_the_column_leaves_the_part_manual()
    {
        var part = Assert.Single(Validate(FreeForm("Run") with { SourceText = new string('x', SessionPart.DescriptionMaxLength + 1) }).Value!.Parts);

        Assert.Equal(PartSource.Manual, part.SourceKind);
    }

    [Fact]
    public void An_amrap_keeps_its_duration_in_seconds_and_its_score()
    {
        var part = Assert.IsType<AmrapPart>(Validate(Amrap("12", "30", "5", "12")).Value!.Parts[0]);

        Assert.Equal((750, 5, 12, "10 pull-ups"), (part.DurationSeconds, part.Rounds, part.ExtraReps, part.Description));
    }

    [Theory]
    [InlineData("0", "01", 1)]
    [InlineData("120", "00", 7200)]
    [InlineData("", "45", 45)]
    [InlineData("7", "", 420)]
    public void An_amrap_duration_runs_from_0_01_to_120_00(string minutes, string seconds, int expected) =>
        Assert.Equal(expected, Assert.IsType<AmrapPart>(Validate(Amrap(minutes, seconds)).Value!.Parts[0]).DurationSeconds);

    [Theory]
    [InlineData("", "", SessionError.DurationRequired)]
    [InlineData("0", "00", SessionError.DurationOutOfRange)]
    [InlineData("120", "01", SessionError.DurationOutOfRange)]
    [InlineData("12", "60", SessionError.DurationInvalid)]
    [InlineData("-1", "00", SessionError.DurationInvalid)]
    [InlineData("1.5", "00", SessionError.DurationInvalid)]
    public void An_amrap_duration_outside_its_range_is_refused(string minutes, string seconds, SessionError expected) =>
        Assert.Equal([new FormError(0, expected)], Validate(Amrap(minutes, seconds)).Errors);

    [Fact]
    public void Blank_rounds_and_reps_count_as_zero_and_one_of_them_must_be_above_zero()
    {
        Assert.Equal(87, Assert.IsType<AmrapPart>(Validate(Amrap(rounds: "", reps: "87")).Value!.Parts[0]).ExtraReps);
        Assert.Equal([new FormError(0, SessionError.ScoreRequired)], Validate(Amrap(rounds: "0", reps: "")).Errors);
    }

    [Theory]
    [InlineData("-1", "0", SessionError.RoundsInvalid)]
    [InlineData("2.5", "0", SessionError.RoundsInvalid)]
    [InlineData("5", "-3", SessionError.ExtraRepsInvalid)]
    [InlineData("5", "trois", SessionError.ExtraRepsInvalid)]
    public void Negative_or_non_integer_score_values_are_refused(string rounds, string reps, SessionError expected) =>
        Assert.Contains(new FormError(0, expected), Validate(Amrap(rounds: rounds, reps: reps)).Errors);

    [Fact]
    public void An_amrap_needs_a_workout_description_too() =>
        Assert.Equal([new FormError(0, SessionError.DescriptionOrMovementsRequired)], Validate(Amrap(description: "")).Errors);
}

// #92: quantities on a movement line.
public class LineQuantityInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);
    private static readonly Guid Echo = Guid.NewGuid();

    private static IReadOnlyList<FormError> Errors(params QuantityFields[] quantities) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "3", Movements: [new(Echo, null, quantities)])], Today).Errors;

    [Fact]
    public void Several_units_are_kept_with_their_values()
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "3", Movements: [new(Echo, null, [new("cal", "15"), new("cal/h", "1 000"), new("kg", "12,5")])])], Today);

        Assert.Empty(errors);
        var line = Assert.Single(Assert.Single(value!.Parts).Movements);
        Assert.Equal([(QuantityUnit.Kg, 12.5m), (QuantityUnit.Cal, 15m), (QuantityUnit.CalPerHour, 1000m)], line.OrderedQuantities().Select(q => (q.Unit, q.Value)));
    }

    [Theory]
    [InlineData("kg", "500,01", SessionError.QuantityOutOfRange)]
    [InlineData("cm", "201", SessionError.QuantityOutOfRange)]
    [InlineData("m", "0", SessionError.QuantityOutOfRange)]
    [InlineData("m", "1,234", SessionError.QuantityTooPrecise)]
    [InlineData("cal", "beaucoup", SessionError.QuantityNotANumber)]
    [InlineData("cal", "", SessionError.QuantityValueRequired)]
    [InlineData("lb", "10", SessionError.QuantityUnitRequired)]
    public void Invalid_quantities_are_refused_on_their_line(string unit, string value, SessionError expected) =>
        Assert.Equal([new FormError(0, expected, Line: 0, Quantity: 0)], Errors(new QuantityFields(unit, value)));

    [Fact]
    public void A_pair_is_kept_on_a_kg_quantity_only()
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "3", Movements: [new(Echo, null, [new("kg", "12,5", Pair: true), new("cm", "60", Pair: true)])])], Today);

        Assert.Empty(errors);
        Assert.Equal([(QuantityUnit.Kg, true), (QuantityUnit.Cm, false)], Assert.Single(Assert.Single(value!.Parts).Movements).OrderedQuantities().Select(q => (q.Unit, q.Pair)));
    }

    [Fact]
    public void A_unit_appears_once_per_line() =>
        Assert.Equal([new FormError(0, SessionError.QuantityUnitRepeated, Line: 0, Quantity: 1)], Errors(new("m", "200"), new("m", "400")));
}

// #96: Renfo, no score, a count, text or movements, and an optional load.
public class AccessoryInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);

    [Fact]
    public void A_renfo_part_keeps_its_text_and_count()
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Accessory, "3 x 12 curls", Times: "3")], Today);

        Assert.Empty(errors);
        var part = Assert.IsType<AccessoryPart>(Assert.Single(value!.Parts));
        Assert.Equal(("3 x 12 curls", (short)3), (part.Description, part.Times));
    }

    [Fact]
    public void A_renfo_part_needs_its_text_or_a_movement() =>
        Assert.Equal(
            [new FormError(0, SessionError.DescriptionOrMovementsRequired)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.Accessory, null)], Today).Errors);
}

// #101: a part done several times.
public class PartTimesInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Amrap(string? times) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, "x", DurationMinutes: "12", Rounds: "5", Times: times)], Today);

    [Theory]
    [InlineData(null, 1)]
    [InlineData("", 1)]
    [InlineData("2", 2)]
    [InlineData("10", 10)]
    public void A_part_is_done_1_to_10_times_once_by_default(string? times, int expected) =>
        Assert.Equal(expected, Assert.Single(Amrap(times).Value!.Parts).Times);

    [Theory]
    [InlineData("0")]
    [InlineData("11")]
    [InlineData("1,5")]
    [InlineData("deux")]
    public void Another_count_is_refused_with_a_message_on_the_field(string times) =>
        Assert.Equal([new FormError(0, SessionError.TimesInvalid)], Amrap(times).Errors);

    [Fact]
    public void A_free_form_part_has_no_count() =>
        Assert.Equal(1, Assert.Single(SessionInput.Validate(Today, null, [new PartFields(PartType.FreeForm, "x", Times: "3")], Today).Value!.Parts).Times);
}

// #94: the load of a whole AMRAP or For Time, as on the EMOM.
// #91: a WOD written as movement lines with their reps.
public class MovementLineInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);
    private static readonly Guid Run = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Amrap(string? description, params LineFields[] lines) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, description, DurationMinutes: "12", Rounds: "3", Movements: lines)], Today);

    [Fact]
    public void Lines_without_text_describe_the_wod_and_keep_their_order_reps_and_repeats()
    {
        var (value, errors) = Amrap(null, new(Run, null), new(Burpee, "10"), new(Run, " 400 "));

        Assert.Empty(errors);
        var part = Assert.Single(value!.Parts);
        Assert.Null(part.Description);
        Assert.Equal([(Run, (short?)null), (Burpee, (short?)10), (Run, (short?)400)], part.Movements.OrderBy(m => m.Position).Select(m => (m.MovementId, m.Reps)));
    }

    [Fact]
    public void Neither_text_nor_lines_is_refused_with_one_message() =>
        Assert.Equal([new FormError(0, SessionError.DescriptionOrMovementsRequired)], Amrap(" ").Errors);

    [Theory]
    [InlineData("0")]
    [InlineData("1000")]
    [InlineData("-3")]
    [InlineData("dix")]
    [InlineData("2,5")]
    public void Reps_outside_1_to_999_are_refused_on_their_line(string reps) =>
        Assert.Equal([new FormError(0, SessionError.MovementRepsInvalid, Line: 1)], Amrap("x", new(Run, "5"), new(Burpee, reps)).Errors);

    [Theory]
    [InlineData("1:00", 60)]
    [InlineData("2", 120)]
    [InlineData("0:05", 5)]
    [InlineData("30:00", 1800)]
    [InlineData("", null)]
    public void A_rest_line_takes_an_optional_duration_and_no_reps(string duration, int? seconds)
    {
        var rest = Guid.NewGuid();
        var (value, errors) = Amrap("x", new(Run, "10"), new(rest, duration, [new("kg", "20")], IsRest: true));

        Assert.Empty(errors);
        var line = Assert.Single(value!.Parts).Movements.Single(m => m.MovementId == rest);
        Assert.Equal((short?)seconds, line.RestSeconds);
        Assert.Null(line.Reps);
        Assert.Empty(line.Quantities);
    }

    [Theory]
    [InlineData("0:04")]
    [InlineData("30:01")]
    [InlineData("1:5")]
    [InlineData("pause")]
    public void A_rest_outside_0_05_to_30_00_is_refused_on_its_line(string duration) =>
        Assert.Equal([new FormError(0, SessionError.RestDurationInvalid, Line: 0)], Amrap("x", new LineFields(Guid.NewGuid(), duration, IsRest: true)).Errors);

    // #561
    [Fact]
    public void Each_set_of_a_rest_line_has_its_own_duration()
    {
        var rest = Guid.NewGuid();
        var (value, errors) = Amrap("x", new(Run, "10"), new(rest, "1:00", IsRest: true, MoreSets: [new("1:30", [new("kg", "20")], Warmup: true), new(""), new("2")]));

        Assert.Empty(errors);
        var sets = Assert.Single(value!.Parts).Lines()[1];
        Assert.Equal([(short?)60, 90, null, 120], sets.Select(s => s.RestSeconds));
        Assert.All(sets, s => Assert.Equal((null, 0, false, rest), (s.Reps, s.Quantities.Count, s.IsWarmup, s.MovementId)));
    }

    [Fact]
    public void A_rest_outside_0_05_to_30_00_is_refused_on_its_set()
    {
        var errors = Amrap("x", new(Run, "10"), new(Guid.NewGuid(), "1:00", IsRest: true, MoreSets: [new("45:00")])).Errors;

        Assert.Equal([new FormError(0, SessionError.RestDurationInvalid, Set: 1, Line: 1)], errors);
    }

    [Fact]
    public void A_rest_line_takes_20_sets_at_most_and_counts_nothing()
    {
        LineFields Rest(int sets) => new(Guid.NewGuid(), "1:00", IsRest: true, MoreSets: [.. Enumerable.Repeat(new LineSetFields("1:00"), sets - 1)]);

        Assert.Empty(Amrap("x", new(Run, "10"), Rest(20)).Errors);
        Assert.Equal([new FormError(0, SessionError.MovementSetCountInvalid, Line: 1)], Amrap("x", new(Run, "10"), Rest(21)).Errors);
        Assert.Equal(0, SessionInput.LineCount(Rest(3)));
        Assert.Equal(10, SessionInput.SumOfSets(new PartFields(PartType.Emom, null, Movements: [new(Run, "10"), Rest(3)])));
    }

    [Fact]
    public void Rest_lines_alone_do_not_describe_a_wod() =>
        Assert.Equal([new FormError(0, SessionError.DescriptionOrMovementsRequired)], Amrap(null, new LineFields(Guid.NewGuid(), "1:00", IsRest: true)).Errors);

    [Fact]
    public void Free_form_parts_still_need_their_text() =>
        Assert.Equal(
            [new FormError(0, SessionError.DescriptionRequired)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.FreeForm, "", Movements: [new(Run)])], Today).Errors);
}

// #32: the rules of a For Time part.
public class ForTimeInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) ForTime(
        ForTimeOutcome? outcome, string capMin = "", string capSec = "", string timeMin = "", string timeSec = "", string? repsAtCap = null, string description = "21-15-9", string? repsMissing = null) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.ForTime, description, CapMinutes: capMin, CapSeconds: capSec, Outcome: outcome, TimeMinutes: timeMin, TimeSeconds: timeSec, RepsAtCap: repsAtCap, RepsMissing: repsMissing)], Today);

    private static IReadOnlyList<SessionError> Codes(IReadOnlyList<FormError> errors) => [.. errors.Select(e => e.Code)];

    [Fact]
    public void A_finished_workout_without_a_cap_keeps_its_time()
    {
        var part = Assert.IsType<ForTimePart>(ForTime(ForTimeOutcome.Finished, timeMin: "8", timeSec: "42").Value!.Parts[0]);

        Assert.Equal((null, ForTimeOutcome.Finished, 522, null), (part.TimeCapSeconds, part.Outcome, part.TimeSeconds, part.RepsAtCap));
    }

    [Fact]
    public void A_capped_workout_keeps_the_cap_and_the_reps_missing_and_ignores_a_typed_time()
    {
        var part = Assert.IsType<ForTimePart>(ForTime(ForTimeOutcome.Capped, "15", "00", "14", "00", repsMissing: "15").Value!.Parts[0]);

        Assert.Equal((900, ForTimeOutcome.Capped, null, 15, null), (part.TimeCapSeconds, part.Outcome, part.TimeSeconds, part.RepsMissing, part.RepsAtCap));
    }

    // #749: the reps done, posted by a page or an entry from before ADR 0053, stay the reps done.
    [Fact]
    public void Reps_done_at_the_cap_are_never_taken_for_reps_missing()
    {
        var part = Assert.IsType<ForTimePart>(ForTime(ForTimeOutcome.Capped, "15", repsAtCap: "143").Value!.Parts[0]);

        Assert.Equal((null, 143), (part.RepsMissing, part.RepsAtCap));
        Assert.Equal(0, Assert.IsType<ForTimePart>(ForTime(ForTimeOutcome.Capped, "15", "", repsAtCap: "0").Value!.Parts[0]).RepsAtCap);
    }

    [Theory]
    [InlineData("0", "01", true)]
    [InlineData("599", "59", true)]
    [InlineData("0", "00", false)]
    [InlineData("600", "00", false)]
    public void A_finishing_time_runs_from_0_01_to_599_59(string minutes, string seconds, bool valid) =>
        Assert.Equal(valid ? [] : [SessionError.TimeOutOfRange], Codes(ForTime(ForTimeOutcome.Finished, timeMin: minutes, timeSec: seconds).Errors));

    [Theory]
    [InlineData("0", "00", SessionError.CapOutOfRange)]
    [InlineData("120", "01", SessionError.CapOutOfRange)]
    [InlineData("15", "75", SessionError.CapInvalid)]
    public void A_cap_runs_from_0_01_to_120_00(string minutes, string seconds, SessionError expected) =>
        Assert.Equal([expected], Codes(ForTime(ForTimeOutcome.Finished, minutes, seconds, "8", "00").Errors));

    [Fact]
    public void A_time_over_the_cap_is_refused_and_equal_to_the_cap_is_accepted()
    {
        Assert.Equal([SessionError.TimeOverCap], Codes(ForTime(ForTimeOutcome.Finished, "15", "00", "15", "01").Errors));
        Assert.Empty(ForTime(ForTimeOutcome.Finished, "15", "00", "15", "00").Errors);
    }

    [Fact]
    public void Capped_needs_a_cap_and_the_reps_missing()
    {
        Assert.Equal([SessionError.CappedWithoutCap], Codes(ForTime(ForTimeOutcome.Capped, repsMissing: "15").Errors));
        Assert.Equal([SessionError.RepsMissingRequired], Codes(ForTime(ForTimeOutcome.Capped, "15", "00", repsAtCap: " ").Errors));
        Assert.Equal([SessionError.RepsMissingInvalid], Codes(ForTime(ForTimeOutcome.Capped, "15", "00", repsMissing: "0").Errors));
        Assert.Equal([SessionError.RepsAtCapInvalid], Codes(ForTime(ForTimeOutcome.Capped, "15", "00", repsAtCap: "-1").Errors));
    }

    [Fact]
    public void Finished_needs_a_time_and_an_outcome_is_required()
    {
        Assert.Equal([SessionError.TimeRequired], Codes(ForTime(ForTimeOutcome.Finished).Errors));
        Assert.Equal([SessionError.OutcomeRequired], Codes(ForTime(null).Errors));
    }

    [Fact]
    public void The_errors_follow_the_form_order_cap_then_workout_then_result() =>
        Assert.Equal(
            [SessionError.CapOutOfRange, SessionError.DescriptionOrMovementsRequired, SessionError.TimeRequired],
            Codes(ForTime(ForTimeOutcome.Finished, "200", "00", description: "").Errors));
}

// #33, #520: the rules of an EMOM part; its result is one number of reps, by default the sum of its sets.
public class EmomInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);

    // The mockup's EMOM: Row 14, 13, 13, 12, 12 cal and Burpee 11, 10, 10, 9, 9 reps, 64 cal + 49 reps = 113.
    private static readonly LineFields[] RowAndBurpees =
    [
        Line(null, "cal", "14", "13", "13", "12", "12"),
        Line("11", null, null, "10", "9", "9", "10"),
    ];

    private static LineFields Line(string? reps, string? unit, string? value, params string[] more) => new(
        Guid.NewGuid(),
        reps,
        value is null ? [] : [new QuantityFields(unit, value)],
        MoreSets: [.. more.Select(m => unit is null ? new LineSetFields(m) : new LineSetFields(null, [new QuantityFields(unit, m)]))]);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Emom(
        string length = "60", string count = "10", string? total = "50", IReadOnlyList<LineFields>? lines = null, string description = "3 power cleans", string? times = null) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Emom, description, IntervalSeconds: length, IntervalCount: count, TotalReps: total, Movements: lines, Times: times)], Today);

    private static IReadOnlyList<SessionError> Codes(IReadOnlyList<FormError> errors) => [.. errors.Select(e => e.Code)];

    [Fact]
    public void The_result_is_one_number_of_reps()
    {
        var part = Assert.IsType<EmomPart>(Emom("90", "8", total: "120").Value!.Parts[0]);

        Assert.Equal((90, 8, 720, 120), (part.IntervalSeconds, part.IntervalCount, part.TotalSeconds, part.TotalReps));
    }

    [Theory]
    [InlineData("9", SessionError.IntervalLengthInvalid)]
    [InlineData("601", SessionError.IntervalLengthInvalid)]
    [InlineData("", SessionError.IntervalLengthRequired)]
    public void The_interval_length_runs_from_10_to_600_seconds(string length, SessionError expected) =>
        Assert.Equal([expected], Codes(Emom(length: length).Errors));

    [Theory]
    [InlineData("0", SessionError.IntervalCountInvalid)]
    [InlineData("121", SessionError.IntervalCountInvalid)]
    [InlineData("", SessionError.IntervalCountRequired)]
    public void The_interval_count_runs_from_1_to_120(string count, SessionError expected) =>
        Assert.Equal([expected], Codes(Emom(count: count).Errors));

    [Theory]
    [InlineData("1")]
    [InlineData("399")]
    [InlineData("99999")]
    public void A_result_from_1_to_99999_is_kept_as_typed_whatever_the_sets(string total) =>
        Assert.Equal(int.Parse(total, System.Globalization.CultureInfo.InvariantCulture), Assert.IsType<EmomPart>(Emom(total: total, lines: RowAndBurpees).Value!.Parts[0]).TotalReps);

    [Theory]
    [InlineData("0")]
    [InlineData("100000")]
    [InlineData("399,5")]
    [InlineData("399.5")]
    [InlineData("-3")]
    [InlineData("beaucoup")]
    public void A_result_that_is_not_a_whole_number_from_1_to_99999_is_refused(string total) =>
        Assert.Equal([SessionError.TotalRepsInvalid], Codes(Emom(total: total).Errors));

    // A post without the script, or an old outbox entry (ADR 0025), sends the result blank.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_blank_result_takes_the_sum_of_the_sets(string? total) =>
        Assert.Equal(113, Assert.IsType<EmomPart>(Emom(total: total, lines: RowAndBurpees).Value!.Parts[0]).TotalReps);

    [Fact]
    public void A_blank_result_is_required_when_the_sets_add_up_to_0()
    {
        Assert.Equal([SessionError.ResultRequired], Codes(Emom(total: "").Errors));
        Assert.Equal([SessionError.ResultRequired], Codes(Emom(total: "", lines: [Line(null, null, null)]).Errors));
    }

    // #101: "2× EMOM 10′".
    [Theory]
    [InlineData("2", 226)]
    [InlineData("", 113)]
    [InlineData("11", 113)]
    public void A_part_done_several_times_multiplies_the_sum(string times, int sum)
    {
        Assert.Equal(sum, SessionInput.SumOfSets(new PartFields(PartType.Emom, null, Movements: RowAndBurpees, Times: times)));
        if (times != "11")
        {
            Assert.Equal(sum, Assert.IsType<EmomPart>(Emom(total: "", lines: RowAndBurpees, times: times).Value!.Parts[0]).TotalReps);
        }
    }

    [Fact]
    public void The_sum_counts_each_set_in_its_own_unit_and_leaves_out_rests_and_values_that_are_not_valid()
    {
        LineFields[] lines =
        [
            Line("10", "kg", "40"),
            Line("5", "m", "200"),
            Line(null, "min", "1,5"),
            new(Guid.NewGuid(), "1:00", IsRest: true),
            Line("7", "cal", "beaucoup"),
            Line("abc", null, null),
        ];

        // 10 reps (kg counts nothing) + 200 m + 90 s + the reps of a set whose calories are not valid.
        Assert.Equal(10 + 200 + 90 + 7, SessionInput.SumOfSets(new PartFields(PartType.Emom, null, Movements: lines)));
    }
}

// #520, #521: what one set counts in a score.
public class SetCountTests
{
    [Theory]
    [InlineData(12, null, "0", 12)]
    [InlineData(null, null, "0", 0)]
    [InlineData(10, QuantityUnit.Kg, "40", 10)]
    [InlineData(10, QuantityUnit.Cm, "60", 10)]
    [InlineData(10, QuantityUnit.CalPerHour, "900", 10)]
    [InlineData(null, QuantityUnit.Cal, "15", 15)]
    [InlineData(3, QuantityUnit.Cal, "12.75", 12)]
    [InlineData(null, QuantityUnit.M, "250", 250)]
    [InlineData(null, QuantityUnit.Second, "45.5", 45)]
    [InlineData(null, QuantityUnit.Minute, "1.5", 90)]
    [InlineData(null, QuantityUnit.Minute, "1.15", 69)]
    [InlineData(null, QuantityUnit.Minute, "0.01", 0)]
    public void A_set_counts_its_calories_metres_or_seconds_rounded_down_else_its_reps(int? reps, QuantityUnit? unit, string value, int count) =>
        Assert.Equal(count, PartMovement.Count(reps, unit is { } u ? [(u, decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))] : []));

    [Fact]
    public void A_set_with_several_quantities_counts_its_calories_first() =>
        Assert.Equal(15, PartMovement.Count(null, [(QuantityUnit.Kg, 20m), (QuantityUnit.M, 100m), (QuantityUnit.Cal, 15m)]));
}

// #43: the rules of a Strength part.
public class StrengthInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);
    private static readonly Guid Squat = Guid.NewGuid();

    private static readonly Guid Front = Guid.NewGuid();

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Strength(Guid? lift, string? note, params (string Reps, string Load)[] sets) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [lift], Sets: [.. sets.Select(s => new SetFields(s.Reps, s.Load))], Note: note)], Today);

    // #103: several lifts, each with its sets, a required cap, and the heaviest load of each lift as the score.
    [Fact]
    public void A_force_part_holds_several_lifts_in_the_order_of_their_first_set_and_scores_the_heaviest_of_each()
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", CapSeconds: "30", Lifts: [Squat, Front],
            Sets: [new("5", "80"), new("3", "90"), new("3", "70", Lift: 1), new("1", "72,5", Lift: 1)])], Today);

        Assert.Empty(errors);
        var part = Assert.IsType<StrengthPart>(Assert.Single(value!.Parts));
        Assert.Equal(630, part.CapSeconds);
        Assert.Equal([Squat, Front], part.LiftIds());
        Assert.Equal([(Squat, 90m), (Front, 72.5m)], part.Heaviest());
    }

    [Theory]
    [InlineData("", "", SessionError.CapRequired)]
    [InlineData("121", "", SessionError.ForceCapOutOfRange)]
    [InlineData("10", "75", SessionError.ForceCapInvalid)]
    public void The_cap_is_required_from_0_01_to_120_00(string minutes, string seconds, SessionError expected) =>
        Assert.Equal(
            [new FormError(0, expected)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: minutes, CapSeconds: seconds, Lifts: [Squat], Sets: [new("5", "80")])], Today).Errors);

    [Fact]
    public void Each_lift_needs_a_lift_and_a_set() =>
        Assert.Equal(
            [new FormError(0, SessionError.LiftRequired, Lift: 1), new FormError(0, SessionError.SetCountInvalid)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [Squat, null], Sets: [new("5", "80")])], Today).Errors);

    [Fact]
    public void A_strength_part_keeps_its_lift_sets_in_order_and_note_and_has_no_description()
    {
        var part = Assert.IsType<StrengthPart>(Strength(Squat, " Tempo ", ("5", "80"), ("5", "80"), ("3", "92,5")).Value!.Parts[0]);

        Assert.Equal([Squat], part.LiftIds());
        Assert.Equal(("Tempo", (string?)null), (part.Note, part.Description));
        Assert.Equal([(0, 5, 80m), (1, 5, 80m), (2, 3, 92.5m)], part.Sets.Select(s => ((int)s.Position, (int)s.Reps, s.LoadKg)));
    }

    [Fact]
    public void Identical_consecutive_sets_are_grouped()
    {
        var part = Assert.IsType<StrengthPart>(Strength(Squat, null, ("5", "100"), ("5", "100"), ("5", "100"), ("3", "110"), ("5", "100")).Value!.Parts[0]);

        Assert.Equal([(3, 5, 100m, false, false, (int?)null), (1, 3, 110m, false, false, (int?)null), (1, 5, 100m, false, false, (int?)null)], part.GroupedSets(Squat));
    }

    // #745, ADR 0053: the % of 1RM prescribed is kept on its set, apart from the load, and may be left out.
    [Fact]
    public void The_percent_prescribed_is_kept_beside_the_load_lifted_and_sets_of_another_percent_group_apart()
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "15", Lifts: [Squat],
            Sets: [new("5", "90", Percent: "75"), new("5", "90", Percent: "75"), new("5", "90"), new("3", "102,5", Percent: " 85 ")])], Today);

        Assert.Empty(errors);
        var part = Assert.IsType<StrengthPart>(Assert.Single(value!.Parts));
        Assert.Equal([(short?)75, 75, null, 85], part.Sets.OrderBy(s => s.Position).Select(s => s.PrescribedPercent));
        Assert.Equal([(2, 5, 90m, false, false, (int?)75), (1, 5, 90m, false, false, null), (1, 3, 102.5m, false, false, 85)], part.GroupedSets(Squat));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("151")]
    [InlineData("7,5")]
    [InlineData("abc")]
    [InlineData("-5")]
    public void A_percent_is_a_whole_number_from_1_to_150(string percent) =>
        Assert.Equal(
            [new FormError(0, SessionError.SetPercentInvalid, Set: 1)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [Squat], Sets: [new("5", "80", Percent: "75"), new("5", "80", Percent: percent)])], Today).Errors);

    [Theory]
    [InlineData("1")]
    [InlineData("150")]
    public void The_bounds_of_the_percent_are_allowed(string percent) =>
        Assert.Empty(SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [Squat], Sets: [new("5", "80", Percent: percent)])], Today).Errors);

    [Fact]
    public void A_load_is_still_required_when_the_percent_is_given() =>
        Assert.Equal(
            [new FormError(0, SessionError.SetLoadRequired, Set: 0)],
            SessionInput.Validate(Today, null, [new PartFields(PartType.Strength, null, CapMinutes: "10", Lifts: [Squat], Sets: [new("5", "", Percent: "75")])], Today).Errors);

    [Fact]
    public void A_lift_and_one_to_twenty_sets_are_required()
    {
        Assert.Equal([new FormError(0, SessionError.LiftRequired, Lift: 0)], Strength(null, null, ("5", "80")).Errors);
        Assert.Equal([new FormError(0, SessionError.SetCountInvalid)], Strength(Squat, null).Errors);
        Assert.Equal([new FormError(0, SessionError.SetCountInvalid)], Strength(Squat, null, [.. Enumerable.Repeat(("1", "50"), 21)]).Errors);
        Assert.Empty(Strength(Squat, null, [.. Enumerable.Repeat(("1", "50"), 20)]).Errors);
    }

    [Theory]
    [InlineData("1", "0", null)]
    [InlineData("100", "500", null)]
    [InlineData("0", "50", SessionError.SetRepsInvalid)]
    [InlineData("101", "50", SessionError.SetRepsInvalid)]
    [InlineData("", "50", SessionError.SetRepsInvalid)]
    [InlineData("5", "", SessionError.SetLoadRequired)]
    [InlineData("5", "500,5", SessionError.SetLoadOutOfRange)]
    [InlineData("5", "-5", SessionError.SetLoadNotANumber)]
    [InlineData("5", "80,125", SessionError.SetLoadTooPrecise)]
    public void Each_set_has_reps_from_1_to_100_and_a_load_from_0_to_500(string reps, string load, SessionError? expected)
    {
        var errors = Strength(Squat, null, ("5", "80"), (reps, load)).Errors;

        Assert.Equal(expected is { } e ? [new FormError(0, e, 1)] : [], errors);
    }

    [Fact]
    public void The_note_is_up_to_300_characters()
    {
        Assert.Empty(Strength(Squat, new string('n', 300), ("5", "80")).Errors);
        Assert.Equal([new FormError(0, SessionError.NoteTooLong)], Strength(Squat, new string('n', 301), ("5", "80")).Errors);
    }
}

// #138: the sets of a movement line.
public class LineSetInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);
    private static readonly Guid Burpee = Guid.NewGuid();

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Amrap(LineFields line) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "3", Movements: [line])], Today);

    [Fact]
    public void Each_set_keeps_its_reps_and_quantity_in_order()
    {
        var (value, errors) = Amrap(new(Burpee, "5", [new("s", "45")], MoreSets: [new("4", [new("min", "1,5")]), new("3")]));

        Assert.Empty(errors);
        var sets = Assert.Single(Assert.Single(value!.Parts).Lines());
        Assert.Equal([(short)5, (short)4, (short)3], sets.Select(s => s.Reps!.Value));
        Assert.Equal([(QuantityUnit.Second, 45m), (QuantityUnit.Minute, 1.5m)], sets.SelectMany(s => s.Quantities).Select(q => (q.Unit, q.Value)));
    }

    [Fact]
    public void Errors_name_their_set_and_each_set_reports_its_unit()
    {
        var errors = Amrap(new(Burpee, "5", [new(null, "1")], MoreSets: [new("0", [new(null, "2")])])).Errors;

        Assert.Equal(
            [new FormError(0, SessionError.QuantityUnitRequired, Line: 0, Quantity: 0), new FormError(0, SessionError.MovementRepsInvalid, Set: 1, Line: 0), new FormError(0, SessionError.QuantityUnitRequired, Set: 1, Line: 0, Quantity: 0)],
            errors);
    }

    [Fact]
    public void A_line_takes_20_sets_at_most()
    {
        Assert.Empty(Amrap(new(Burpee, "5", MoreSets: [.. Enumerable.Repeat(new LineSetFields("5"), 19)])).Errors);
        Assert.Equal(
            [new FormError(0, SessionError.MovementSetCountInvalid, Line: 0)],
            Amrap(new(Burpee, "5", MoreSets: [.. Enumerable.Repeat(new LineSetFields("5"), 20)])).Errors);
    }
}

// #521: an AMRAP's last round, movement by movement.
public class LastRoundInputTests
{
    private static readonly DateTime Today = new(2026, 12, 5, 18, 30, 0);
    private static readonly Guid Run = Guid.NewGuid();
    private static readonly Guid Burpee = Guid.NewGuid();
    private static readonly Guid Rest = Guid.NewGuid();

    // ADR 0053: the unfinished round as one total is less than a round; without a complete round it is the score itself.
    [Theory]
    [InlineData("5", "17", null)]
    [InlineData("5", "18", SessionError.LastRoundOverRound)]
    [InlineData("0", "130", null)]
    [InlineData("0", "0", SessionError.ScoreRequired)]
    public void A_total_is_less_than_a_round_unless_it_is_the_whole_score(string rounds, string extra, SessionError? expected)
    {
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: rounds, ExtraReps: extra, TotalRound: true, Movements: [new(Burpee, "10", LastRound: "x"), new(Run, "8")])], Today);

        Assert.Equal(expected is { } code ? [new FormError(0, code)] : [], errors);
        if (expected is null)
        {
            var part = Assert.IsType<AmrapPart>(Assert.Single(value!.Parts));
            Assert.Equal((int.Parse(rounds, System.Globalization.CultureInfo.InvariantCulture), int.Parse(extra, System.Globalization.CultureInfo.InvariantCulture), null), (part.Rounds, part.ExtraReps, part.LastRoundReps));
        }
    }

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) LastRound(bool? full, string? extraReps, params LineFields[] lines) =>
        SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: "5", ExtraReps: extraReps, Movements: lines, FullRound: full)], Today);

    private static LineFields[] RoundOf(string? run, string? pullUps, string? burpees) =>
    [
        new(Run, null, [new("m", "400")], LastRound: run),
        new(Burpee, "10", LastRound: pullUps),
        new(Rest, "1:00", IsRest: true, LastRound: "99"),
        new(Burpee, "8", LastRound: burpees),
    ];

    [Fact]
    public void The_extra_reps_are_the_sum_of_the_tiles_each_line_in_its_own_unit()
    {
        var (value, errors) = LastRound(false, "999", RoundOf("400", "10", " 3 "));

        Assert.Empty(errors);
        var part = Assert.IsType<AmrapPart>(Assert.Single(value!.Parts));
        Assert.Equal((5, 413), (part.Rounds, part.ExtraReps));
        // One entry per line in line order; the rest line has no tile and its value is ignored.
        Assert.Equal([400, 10, 0, 3], part.LastRoundReps!);
    }

    [Fact]
    public void A_blank_tile_is_0_and_a_tile_of_0_still_stores_the_round()
    {
        var part = Assert.IsType<AmrapPart>(Assert.Single(LastRound(false, null, RoundOf("", "0", null)).Value!.Parts));

        Assert.Equal(0, part.ExtraReps);
        Assert.Equal([0, 0, 0, 0], part.LastRoundReps!);
    }

    [Theory]
    [InlineData("401", "10", "3", SessionError.LastRoundOverCount, 0)]
    [InlineData("400", "11", "3", SessionError.LastRoundOverCount, 1)]
    [InlineData("400", "10", "-1", SessionError.LastRoundInvalid, 3)]
    [InlineData("400", "trois", "3", SessionError.LastRoundInvalid, 1)]
    public void A_tile_above_its_line_or_not_a_whole_number_is_refused_on_its_line(string run, string pullUps, string burpees, SessionError expected, int line)
    {
        Assert.Equal([new FormError(0, expected, Line: line)], LastRound(false, null, RoundOf(run, pullUps, burpees)).Errors);
    }

    [Fact]
    public void The_maximum_of_a_tile_is_its_line_counted_over_its_sets_minutes_as_seconds_not_times_the_part()
    {
        LineFields plank = new(Burpee, null, [new("min", "1,5")], MoreSets: [new(null, [new("s", "30")])], LastRound: "120");
        LineFields single = new(Run, "1", LastRound: "0"); // one set: the line is summed, the rounds are typed

        Assert.Equal(120, SessionInput.LineCount(plank));
        Assert.Equal(QuantityUnit.Second, SessionInput.LineUnit(plank));
        Assert.Null(SessionInput.LineUnit(new LineFields(Burpee, "10")));
        Assert.Equal(15, SessionInput.LineCount(new LineFields(Run, "10", [new("cal", "15")])));
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: "5", Movements: [plank, single], Times: "3", FullRound: false)], Today);
        Assert.Empty(errors);
        Assert.Equal(120, Assert.IsType<AmrapPart>(Assert.Single(value!.Parts)).ExtraReps);
        Assert.Equal([new FormError(0, SessionError.LastRoundOverCount, Line: 0)], LastRound(false, null, plank with { LastRound = "121" }, single).Errors);
    }

    [Fact]
    public void A_complete_round_ignores_the_tiles_and_stores_no_last_round()
    {
        var part = Assert.IsType<AmrapPart>(Assert.Single(LastRound(true, "12", RoundOf("999", "x", "3")).Value!.Parts));

        Assert.Equal((5, 0), (part.Rounds, part.ExtraReps));
        Assert.Null(part.LastRoundReps);
    }

    [Fact]
    public void A_post_without_the_bar_or_a_part_without_a_counted_line_keeps_its_typed_extra_reps()
    {
        // A page from before the tiles (ADR 0025): an old outbox entry.
        var old = Assert.IsType<AmrapPart>(Assert.Single(LastRound(null, "12", RoundOf("400", "10", "3")).Value!.Parts));
        Assert.Equal(12, old.ExtraReps);
        Assert.Null(old.LastRoundReps);

        var uncounted = Assert.IsType<AmrapPart>(Assert.Single(LastRound(false, "7", new LineFields(Burpee, null, LastRound: "3"), new LineFields(Rest, "1:00", IsRest: true)).Value!.Parts));
        Assert.Equal(7, uncounted.ExtraReps);
        Assert.Null(uncounted.LastRoundReps);

        Assert.Equal([new FormError(0, SessionError.ExtraRepsInvalid)], LastRound(false, "x", new LineFields(Burpee, null)).Errors);
    }

    [Fact]
    public void No_round_and_an_empty_last_round_is_no_score()
    {
        var errors = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: "0", Movements: RoundOf("0", "", "0"), FullRound: false)], Today).Errors;

        Assert.Equal([new FormError(0, SessionError.ScoreRequired)], errors);
    }

    // #684: one set of each movement is one round.
    private static LineFields Sets(Guid movement, params string[] reps) =>
        new(movement, reps[0], MoreSets: [.. reps.Skip(1).Select(r => new LineSetFields(r))]);

    [Fact]
    public void The_rounds_are_the_fewest_sets_of_the_lines_that_count_and_a_tile_takes_the_last_set()
    {
        var lines = new[] { Sets(Burpee, "10", "10", "10", "10", "10"), Sets(Run, "10", "10", "9"), new LineFields(Rest, "1:00", IsRest: true), Sets(Burpee, "", "") };

        var (setRounds, counts) = SessionInput.RoundCounts(lines);
        Assert.Equal(3, setRounds);
        Assert.Equal([10, 9, 0, 0], counts);
        var (value, errors) = LastRound(false, null, [.. lines.Select(l => l with { LastRound = "0" })]);
        Assert.Empty(errors);
        var part = Assert.IsType<AmrapPart>(Assert.Single(value!.Parts));
        Assert.Equal((3, 0), (part.Rounds, part.ExtraReps));
    }

    [Fact]
    public void The_typed_rounds_are_ignored_when_the_sets_make_them_and_the_last_round_is_checked_against_one_set()
    {
        LineFields[] lines = [Sets(Burpee, "10", "10", "10"), Sets(Run, "5", "5")];
        var (value, errors) = SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Rounds: "99", Movements: [lines[0] with { LastRound = "10" }, lines[1] with { LastRound = "4" }], FullRound: false)], Today);

        Assert.Empty(errors);
        var part = Assert.IsType<AmrapPart>(Assert.Single(value!.Parts));
        Assert.Equal((2, 14), (part.Rounds, part.ExtraReps));
        Assert.Equal([10, 4], part.LastRoundReps!);
        Assert.Equal([new FormError(0, SessionError.LastRoundOverCount, Line: 1)], SessionInput.Validate(Today, null, [new PartFields(PartType.Amrap, null, DurationMinutes: "20", Movements: [lines[0] with { LastRound = "10" }, lines[1] with { LastRound = "6" }], FullRound: false)], Today).Errors);
    }

    [Fact]
    public void A_line_with_one_set_keeps_the_rounds_typed_and_the_sum_of_its_sets()
    {
        LineFields[] lines = [Sets(Burpee, "10", "10", "10"), Sets(Run, "5")];

        Assert.Null(SessionInput.RoundCounts(lines).Rounds);
        Assert.Equal([30, 5], SessionInput.RoundCounts(lines).Counts);
        Assert.Null(SessionInput.RoundCounts([new LineFields(Rest, "1:00", IsRest: true)]).Rounds);
        var part = Assert.IsType<AmrapPart>(Assert.Single(LastRound(true, null, lines).Value!.Parts));
        Assert.Equal(5, part.Rounds);
    }

    [Theory]
    [InlineData(0, new[] { 0, 0, 0 })]
    [InlineData(413, new[] { 400, 10, 3 })]
    [InlineData(418, new[] { 400, 10, 8 })]
    public void Extra_reps_are_spread_over_the_tiles_in_line_order_each_up_to_its_count(int extra, int[] expected)
    {
        Assert.Equal(expected, SessionInput.Spread(extra, [400, 10, 8])!);
    }

    [Fact]
    public void Extra_reps_that_do_not_fit_in_one_round_are_not_spread()
    {
        Assert.Null(SessionInput.Spread(419, [400, 10, 8]));
        Assert.Equal([0, 5, 0], SessionInput.Spread(5, [0, 10, 8])!);
    }
}
