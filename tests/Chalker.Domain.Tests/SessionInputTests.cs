using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #26 and #31: the rules of the session form.
public class SessionInputTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Validate(params PartFields[] parts) =>
        SessionInput.Validate(Today, null, null, parts, Today);

    private static PartFields FreeForm(string? description) => new(PartType.FreeForm, description);

    private static PartFields Amrap(string? minutes = "12", string? seconds = "00", string? rounds = "5", string? reps = "12", string? description = "10 pull-ups") =>
        new(PartType.Amrap, description, minutes, seconds, rounds, reps);

    [Fact]
    public void Valid_input_keeps_line_breaks_as_typed_and_blank_optional_fields_become_null()
    {
        var (value, errors) = SessionInput.Validate(Today, "  ", "\r\n", [FreeForm("21-15-9\r\nThrusters\r\n\r\nPull-ups")], Today);

        Assert.Empty(errors);
        Assert.Null(value!.Title);
        Assert.Null(value.Notes);
        Assert.Equal("21-15-9\nThrusters\n\nPull-ups", Assert.IsType<FreeFormPart>(Assert.Single(value.Parts)).Description);
    }

    [Fact]
    public void A_line_break_counts_as_one_character()
    {
        var (value, errors) = Validate(FreeForm(string.Join("\r\n", Enumerable.Repeat("x", 1000))));

        Assert.Empty(errors);
        Assert.Equal(1999, value!.Parts[0].Description.Length);
    }

    [Theory]
    [InlineData(null, SessionError.DateRequired)]
    [InlineData("2026-12-06", SessionError.DateInFuture)]
    public void The_date_is_required_and_not_after_today(string? date, SessionError expected)
    {
        var (_, errors) = SessionInput.Validate(date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), null, null, [FreeForm("Run")], Today);

        Assert.Equal([new FormError(null, expected)], errors);
    }

    [Fact]
    public void Lengths_are_checked_at_their_limits()
    {
        Assert.Empty(SessionInput.Validate(Today, new string('t', 100), new string('n', 2000), [FreeForm(new string('d', 2000))], Today).Errors);
        Assert.Equal(
            [new(null, SessionError.TitleTooLong), new(null, SessionError.NotesTooLong), new FormError(0, SessionError.DescriptionTooLong)],
            SessionInput.Validate(Today, new string('t', 101), new string('n', 2001), [FreeForm(new string('d', 2001))], Today).Errors);
        Assert.Equal([new FormError(0, SessionError.DescriptionRequired)], Validate(FreeForm(" \n ")).Errors);
    }

    [Fact]
    public void A_new_session_places_its_parts_in_order()
    {
        var (value, _) = Validate(FreeForm("Run"));

        var session = Session.Create(value!, DateTimeOffset.UnixEpoch);

        var part = Assert.IsType<FreeFormPart>(Assert.Single(session.Parts));
        Assert.Equal((0, session.Id, PartSource.Manual), (part.Position, part.SessionId, part.SourceKind));
        Assert.NotEqual(Guid.Empty, part.Id);
        Assert.Equal(session.CreatedAt, session.UpdatedAt);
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
        Assert.Equal([new FormError(0, SessionError.DescriptionRequired)], Validate(Amrap(description: "")).Errors);
}
