using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #15: levels within a skill, from the first rep to the goal.
public class SkillLevelTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_skill_page_shows_the_state_the_goal_and_a_native_slider_on_the_levels()
    {
        var page = await Get(await _app.SignedInBrowser(StubUser.Member()), "/skills/ring-row");

        Assert.Equal("Disponible", page.QuerySelector("p.state")!.TextContent.Trim());
        Assert.Contains("10 reps", page.QuerySelector("p.goal")!.TextContent, StringComparison.Ordinal);
        var range = page.QuerySelector("input[type=range][name=Position]")!;
        Assert.Equal(("0", "5", "1", "0"), (range.GetAttribute("min"), range.GetAttribute("max"), range.GetAttribute("step"), range.GetAttribute("value")));
        Assert.Equal(["0", "1", "3", "5", "8", "10"], page.QuerySelectorAll(".lv-scale span").Select(s => s.TextContent));
        Assert.Equal(
            "Pas encore|1re rep · 1 rep|En progrès · 3 reps|En progrès · 5 reps|En progrès · 8 reps|Acquis · 10 reps",
            range.GetAttribute("data-words"));
        Assert.Equal("Pas encore", page.QuerySelector("output[for=level]")!.TextContent);
    }

    [Theory]
    [InlineData("ring-row", 1, "is-first", "1re rep · 1/10 reps")]
    [InlineData("ring-row", 3, "is-progress", "En progrès · 5/10 reps")]
    [InlineData("bar-dip", 4, "is-achieved", "Acquis")]
    [InlineData("bar-muscle-up", 1, "is-first", "1re rep · 1/2 reps")]
    [InlineData("legless-rope-climb", 1, "is-achieved", "Acquis")]
    [InlineData("wall-handstand-hold", 1, "is-first", "1er palier · 5/30 s")]
    public async Task A_saved_level_gives_the_state_with_the_date_of_the_day(string key, int position, string css, string state)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var today = await Today(browser, key);

        await Save(browser, key, position, today, confirmed: true);

        var page = await Get(browser, $"/skills/{key}");
        var line = page.QuerySelector("p.state")!;
        Assert.Contains(css, line.ClassList);
        var date = DateOnly.Parse(today, CultureInfo.InvariantCulture).ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        // The badge of a started skill holds its best set, before the words.
        Assert.EndsWith($"{state}, depuis le {date}", line.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal(position.ToString(CultureInfo.InvariantCulture), page.QuerySelector("#level")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_lower_level_is_announced_and_unlocks_nothing_then_the_goal_announces_what_it_unlocked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var first = await Save(browser, "ring-row", 1, "2026-06-01");
        Assert.Equal("/skills/ring-row?marked=true", first.Headers.Location!.OriginalString);
        Assert.Equal("1re rep enregistrée\u202f!", await Announcement(browser));

        await Save(browser, "ring-row", 3, "2026-06-02");
        Assert.Equal("Nouveau palier\u00a0: 5 reps\u202f!", await Announcement(browser));
        Assert.DoesNotContain("Box pull-up.", (await Get(browser, "/skills/ring-row?marked=true")).QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Verrouillé", (await Get(browser, "/skills/box-pull-up")).QuerySelector("p.state")!.TextContent.Trim());

        await Save(browser, "ring-row", 5, "2026-06-03");
        var page = await Get(browser, "/skills/ring-row?marked=true");
        Assert.Equal("Ring row acquis\u202f!", page.QuerySelector("[role=status] .alert-title")!.TextContent);
        Assert.Contains("Nouveau skill disponible\u00a0: Box pull-up.", page.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_announcement_adds_one_of_a_dozen_lines_that_changes_from_one_time_to_the_next()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 1, "2026-06-01");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < 30; i++)
        {
            seen.Add((await Get(browser, "/skills/ring-row?marked=true")).QuerySelector("[role=status] #cheer")!.TextContent);
        }

        // 30 draws among 12 all alike would be a one in 10^31 chance.
        Assert.True(seen.Count > 1);
        // A missing resource would show its key.
        Assert.DoesNotContain(seen, line => line.StartsWith("Cheer.", StringComparison.Ordinal));
        Assert.Null((await Get(browser, "/skills/ring-row")).QuerySelector("#cheer"));
    }

    [Fact]
    public async Task Only_the_current_level_keeps_a_date_and_a_note_and_it_can_be_lowered()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 5, "2026-06-01", "Ancienne note");

        var lowered = await Save(browser, "ring-row", 2, "2026-05-01");

        Assert.Equal("/skills/ring-row", lowered.Headers.Location!.OriginalString);
        var page = await Get(browser, "/skills/ring-row");
        Assert.EndsWith("En progrès · 3/10 reps, depuis le 1 mai 2026", page.QuerySelector("p.state")!.TextContent.Trim(), StringComparison.Ordinal);
        var mine = page.QuerySelector("[aria-labelledby=h-ach]")!.TextContent;
        Assert.Contains("3 reps · En progrès", mine, StringComparison.Ordinal);
        Assert.DoesNotContain("Ancienne note", mine, StringComparison.Ordinal);
        Assert.Equal([3], await Levels());
    }

    [Theory]
    [InlineData("/skills/ring-row")]
    [InlineData("/skills/ring-row/remove")]
    public async Task Saving_zero_or_removing_asks_for_confirmation_before_it_clears(string from)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 2, "2026-06-01", "Secret");

        if (from == "/skills/ring-row")
        {
            var zero = await Save(browser, "ring-row", 0, "2026-06-02");
            Assert.Equal("/skills/ring-row/remove", zero.Headers.Location!.OriginalString);
        }

        var confirmation = await Get(browser, "/skills/ring-row/remove");
        Assert.Contains("redeviendra «\u00a0Disponible\u00a0»", confirmation.QuerySelector(".alert")!.TextContent, StringComparison.Ordinal);
        Assert.Equal([3], await Levels());

        await browser.Post("/skills/ring-row/remove", await browser.AntiforgeryToken("/skills/ring-row/remove"));

        Assert.Empty(await Levels());
    }

    [Fact]
    public async Task A_level_on_a_locked_skill_asks_for_confirmation_and_names_how_far_each_prerequisite_is()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-dip", 3, "2026-06-01", confirmed: true);

        var asked = await Save(browser, "ring-muscle-up", 1, "2026-06-02");

        var confirmation = await asked.ReadHtml();
        Assert.Equal("Enregistrer 1 rep sur Ring muscle-up\u202f?", confirmation.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Ring dip (3/5)", "Chest-to-bar pull-up"], confirmation.QuerySelectorAll(".alert li").Select(l => l.TextContent));
        Assert.Equal("1", confirmation.QuerySelector("input[name=Position]")!.GetAttribute("value"));
        Assert.Equal([3], await Levels());

        await Save(browser, "ring-muscle-up", 1, "2026-06-02", confirmed: true);

        Assert.Equal([1, 3], await Levels());
        // Once started the skill is no longer locked: no second confirmation.
        Assert.Equal(HttpStatusCode.Redirect, (await Save(browser, "ring-muscle-up", 2, "2026-06-03")).StatusCode);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("6")]
    [InlineData("x")]
    public async Task A_position_that_is_not_on_the_slider_is_refused(string position)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");

        var response = await browser.Post("/skills/ring-row", token, ("Position", position), ("Date", "2026-06-01"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await Levels());
    }

    [Fact]
    public async Task The_trees_and_the_mini_tree_show_the_five_states_with_the_best_set_and_the_legend_lists_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 5, "2026-06-01");
        await Save(browser, "box-pull-up", 1, "2026-06-01");
        await Save(browser, "single-leg-box-pull-up", 2, "2026-06-01", confirmed: true);

        var tree = await Get(browser, "/skills/tree/pulling");

        string State(string key) => tree.QuerySelector($"a.node[href='/skills/{key}']")!.GetAttribute("class")!.Split(' ')[^1];
        Assert.Equal(
            ["is-achieved", "is-first", "is-progress", "is-locked"],
            [State("ring-row"), State("box-pull-up"), State("single-leg-box-pull-up"), State("kipping-pull-up")]);
        var progress = tree.QuerySelector("a.node[href='/skills/single-leg-box-pull-up']")!;
        Assert.Equal("2", progress.QuerySelector("text.lv-glyph")!.TextContent);
        Assert.EndsWith("En progrès, 2 sur 6 reps", progress.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Equal(["Verrouillé", "Disponible", "1re rep", "En progrès", "Acquis"], tree.QuerySelectorAll(".legend li").Select(l => l.LastChild!.TextContent.Trim()));

        var mini = await Get(browser, "/skills/box-pull-up");
        Assert.Equal("1", mini.QuerySelector(".mt-self.is-first .lv-num")!.TextContent);
        Assert.Equal("2", mini.QuerySelector(".mt-col.next a.is-progress .lv-num")!.TextContent);
    }

    [Fact]
    public async Task The_home_tiles_count_full_unlocks_and_put_started_skills_first_with_their_best_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 5, "2026-06-01");
        await Save(browser, "strict-pull-up", 1, "2026-06-01", confirmed: true);

        var page = await Get(browser, "/");

        Assert.Equal("Skills 1/34 acquis · 1 en cours", page.QuerySelector("main h2")!.TextContent);
        var tile = page.QuerySelector("a.family-tile[href='/skills/tree/pulling']")!;
        Assert.Equal(["Ring row"], tile.QuerySelectorAll(".tile-names.is-achieved li").Select(l => l.TextContent));
        Assert.Equal(["Strict pull-up 1/3 reps", "Box pull-up"], tile.QuerySelectorAll(".tile-names.is-available li").Select(l => l.TextContent));
        Assert.Equal("1/12 acquis, 1 en cours", tile.QuerySelector(".ring-count")!.TextContent);
        Assert.Equal("16 100", tile.QuerySelector(".ring-started")!.GetAttribute("stroke-dasharray"));
        Assert.Equal("8 100", tile.QuerySelector(".ring-value")!.GetAttribute("stroke-dasharray"));
    }

    [Fact]
    public async Task The_renfo_picker_offers_the_started_skills_then_the_available_ones()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "ring-row", 5, "2026-06-01");
        await Save(browser, "strict-pull-up", 2, "2026-06-01", confirmed: true);

        var page = await Get(browser, "/skills/renfo?family=pulling&step=skills");

        var offered = page.QuerySelectorAll("main label.pick").ToList();
        // #297: the achieved ring row and the locked skills are not shown.
        Assert.Equal(2, offered.Count);
        Assert.Equal("strict-pull-up", offered[0].QuerySelector("input")!.GetAttribute("value"));
        Assert.Equal("En progrès · 2/3", offered[0].QuerySelector(".pick-note")!.TextContent);
        Assert.Equal("box-pull-up", offered[1].QuerySelector("input")!.GetAttribute("value"));
    }

    private static async Task<HttpResponseMessage> Save(
        HttpClient browser, string key, int position, string date, string note = "", bool confirmed = false)
    {
        var token = await browser.AntiforgeryToken("/profile");
        return await browser.Post(
            $"/skills/{key}", token,
            ("Position", position.ToString(CultureInfo.InvariantCulture)), ("Date", date), ("Note", note), ("Confirmed", confirmed ? "true" : "false"));
    }

    private static async Task<string> Today(HttpClient browser, string key) =>
        (await Get(browser, $"/skills/{key}")).QuerySelector("#date")!.GetAttribute("value")!;

    private static async Task<string> Announcement(HttpClient browser) =>
        (await Get(browser, "/skills/ring-row?marked=true")).QuerySelector("[role=status] .alert-title")!.TextContent;

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private async Task<List<int>> Levels()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT level AS \"Value\" FROM skill_achievements ORDER BY level").ToListAsync(TestContext.Current.CancellationToken);
    }
}
