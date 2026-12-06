using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #26: the rules of the session form.
public class SessionInputTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Fact]
    public void Valid_input_keeps_line_breaks_as_typed_and_blank_optional_fields_become_null()
    {
        var (value, errors) = SessionInput.Validate(Today, "  ", "\r\n", "21-15-9\r\nThrusters\r\n\r\nPull-ups", Today);

        Assert.Empty(errors);
        Assert.Equal(new SessionInput.Valid(Today, null, null, "21-15-9\nThrusters\n\nPull-ups"), value);
    }

    [Fact]
    public void A_line_break_counts_as_one_character()
    {
        var description = string.Join("\r\n", Enumerable.Repeat("x", 1000));

        var (value, errors) = SessionInput.Validate(Today, null, null, description, Today);

        Assert.Empty(errors);
        Assert.Equal(1999, value!.Description.Length);
    }

    [Theory]
    [InlineData(null, SessionError.DateRequired)]
    [InlineData("2026-12-06", SessionError.DateInFuture)]
    public void The_date_is_required_and_not_after_today(string? date, SessionError expected)
    {
        var (_, errors) = SessionInput.Validate(date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), null, null, "Run", Today);

        Assert.Equal([expected], errors);
    }

    [Fact]
    public void Lengths_are_checked_at_their_limits()
    {
        Assert.Empty(SessionInput.Validate(Today, new string('t', 100), new string('n', 2000), new string('d', 2000), Today).Errors);
        Assert.Equal(
            [SessionError.TitleTooLong, SessionError.NotesTooLong, SessionError.DescriptionTooLong],
            SessionInput.Validate(Today, new string('t', 101), new string('n', 2001), new string('d', 2001), Today).Errors);
        Assert.Equal([SessionError.DescriptionRequired], SessionInput.Validate(Today, null, null, " \n ", Today).Errors);
    }

    [Fact]
    public void A_new_session_has_one_free_form_part_at_position_zero()
    {
        var (value, _) = SessionInput.Validate(Today, "WOD", null, "Run", Today);

        var session = Session.Create(value!, DateTimeOffset.UnixEpoch);

        var part = Assert.Single(session.Parts);
        Assert.Equal((PartType.FreeForm, (short)0, "Run", PartSource.Manual, session.Id), (part.Type, part.Position, part.Description, part.SourceKind, part.SessionId));
        Assert.Equal(session.CreatedAt, session.UpdatedAt);
    }
}
