using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Web.Tests;

/// <summary>
/// The name filter of the photo import (#489): every row of <c>BoardNames/board-names.json</c> is a name read on a real
/// board with the movement it must end up as. Adding a board adds rows; see docs/how-to/amend-the-board-name-filter.md.
/// </summary>
public sealed class BoardNameTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> Rows()
    {
        var rows = Fixture().Rows;
        return [.. rows.Select(r => $"{r.Board} {r.Name}")];
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void A_name_read_on_a_board_ends_up_as_the_movement_expected(string row)
    {
        var expected = Fixture().Rows.Single(r => $"{r.Board} {r.Name}" == row);
        var catalogue = MovementSeed.LoadCatalogue();
        var choices = new MovementChoices(catalogue.All.Select(m => Movement.Seeded(m.Name, m.IsLift, DateTimeOffset.UnixEpoch)), catalogue);
        var rules = BoardNameRules.Load();

        var cleaned = rules.Clean(expected.Name);
        var (choice, options) = MovementMatcher.Resolve(cleaned, expected.Context ?? expected.Name, choices, MovementAliases.Load());

        if (expected.Cleaned is not null)
        {
            Assert.Equal(expected.Cleaned, cleaned);
        }

        Assert.Equal(expected.Expected == "unknown" ? null : expected.Expected, choice?.Name);
        Assert.Equal(expected.Options ?? [], options.Select(o => o.Name));
    }

    [Fact]
    public void The_fixture_has_one_row_per_name_and_board()
    {
        var keys = Fixture().Rows.Select(r => $"{r.Board} {r.Name}").ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Theory]
    [InlineData("""{"leadingPatterns":[""],"removePatterns":[],"trailingParentheses":true}""")]
    [InlineData("""{"leadingPatterns":[],"removePatterns":["(unclosed"],"trailingParentheses":true}""")]
    [InlineData("""{"leadingPatterns":[],"removePatterns":["x*"],"trailingParentheses":true}""")]
    [InlineData("""{"leadingPatterns":[],"removePatterns":[],"trailingParentheses":true,"other":1}""")]
    public void A_broken_rule_file_is_refused(string json) =>
        Assert.ThrowsAny<Exception>(() => BoardNameRules.Parse(json));

    private static FixtureFile Fixture() =>
        JsonSerializer.Deserialize<FixtureFile>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "BoardNames", "board-names.json")), Web)!;

    private sealed record FixtureFile(List<Row> Rows);

    private sealed record Row(string Board, string Name, string Expected, string? Context = null, string? Cleaned = null, List<string>? Options = null);
}
