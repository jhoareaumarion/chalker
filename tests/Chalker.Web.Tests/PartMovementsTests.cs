using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #60: list the movements of a workout from the catalogue.
public class PartMovementsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_picker_shows_the_three_groups_closed_with_their_counts_sorted_by_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Action", "mv-open-1")]);

        Assert.Equal("127 mouvements en 4 groupes.", page.QuerySelector("#p1-pick [role=status] [data-count]")!.TextContent.Trim());
        var groups = page.QuerySelectorAll("#p1-pick details.choice-group");
        Assert.Equal(["Cardio 7", "Gym 60", "Haltéro 59", "Repos 1"], groups.Select(g => Squash(g.QuerySelector("summary")!.TextContent)));
        Assert.All(groups, g => Assert.False(g.HasAttribute("open")));
        var weights = groups[2].QuerySelectorAll("label.check").Select(l => l.TextContent.Trim()).ToList();
        Assert.Contains("Back squat", weights);
        Assert.Contains("Wall ball", weights);
        Assert.Equal(weights.OrderBy(n => n.ToLowerInvariant(), StringComparer.Ordinal), weights);
        Assert.Equal("Bike erg", groups[0].QuerySelector("label.check")!.TextContent.Trim());
    }

    [Theory]
    [InlineData("pull up")]
    [InlineData("pullup")]
    [InlineData("PULL-UP")]
    [InlineData("Pùll-ùp")]
    public async Task The_search_ignores_case_accents_hyphens_and_spaces_and_shows_only_matching_groups(string query)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Picking", "true"), ("Parts[0].Query", query), ("Action", "mv-search-1")]);

        var group = Assert.Single(page.QuerySelectorAll("#p1-pick details.choice-group[open]"));
        Assert.Equal("Gym 7", Squash(group.QuerySelector("summary")!.TextContent));
        Assert.Equal(["Box chest-to-bar pull-up", "Box pull-up", "Chest-to-bar pull-up", "Pull-up", "Scap pull-up", "Single-leg box chest-to-bar pull-up", "Single-leg box pull-up"], group.QuerySelectorAll("li:not([hidden]) label.check").Select(l => l.TextContent.Trim()));
        Assert.StartsWith($"7 mouvements sur 127 contiennent « {query} ».", page.QuerySelector("#p1-pick [role=status] [data-count]")!.TextContent.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_search_without_a_match_says_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "emom"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "sandbag carry"), ("Action", "mv-search-1")]);

        Assert.StartsWith("Aucun mouvement ne contient « sandbag carry ».", page.QuerySelector("#p1-pick [role=status] [data-count]")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Empty(page.QuerySelectorAll("#p1-pick details:not([hidden])"));
        Assert.NotNull(page.QuerySelector("button[value='mv-clear-1']"));
    }

    [Fact]
    public async Task Ticked_movements_are_added_in_order_and_a_listed_one_can_be_added_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, pullUp) = (await Id("thruster"), await Id("pull-up"));

        var page = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Description", "Fran"), ("Parts[0].Picking", "true"), ("Parts[0].Add", thruster), ("Parts[0].Add", pullUp), ("Action", "mv-add-1")]);

        Assert.Equal(["Thruster", "Pull-up"], page.QuerySelectorAll("#p1-mv ol .row-title").Select(t => t.TextContent));
        Assert.Null(page.QuerySelector("#p1-pick"));
        Assert.Equal("Fran", page.QuerySelector("textarea#p1-desc")!.TextContent);

        var reopened = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", thruster), ("Parts[0].Movements[1]", pullUp), ("Action", "mv-open-1")]);
        var label = reopened.QuerySelectorAll("#p1-pick label.check").Single(l => l.TextContent.Trim().StartsWith("Pull-up", StringComparison.Ordinal));
        Assert.Contains("déjà dans la partie", label.TextContent, StringComparison.Ordinal);
        var box = label.QuerySelector("input")!;
        Assert.False(box.HasAttribute("checked") || box.HasAttribute("disabled"));

        // #91: the same movement can be on several lines.
        var again = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", thruster), ("Parts[0].Movements[1]", pullUp), ("Parts[0].Picking", "true"), ("Parts[0].Add", thruster), ("Action", "mv-add-1")]);
        Assert.Equal(["Thruster", "Pull-up", "Thruster"], again.QuerySelectorAll("#p1-mv ol .row-title").Select(t => t.TextContent));
    }

    [Fact]
    public void Movements_move_up_and_down_are_removed_and_stop_at_fifteen()
    {
        var part = new PartForm { Type = "amrap", Movements = ["a", "b", "c"] };
        var parts = new List<PartForm> { part };

        PartActions.Apply(parts, "mv-up-1-3");
        Assert.Equal(["a", "c", "b"], part.Movements);
        PartActions.Apply(parts, "mv-down-1-1");
        Assert.Equal(["c", "a", "b"], part.Movements);
        PartActions.Apply(parts, "mv-remove-1-2");
        Assert.Equal(["c", "b"], part.Movements);

        part.Add = [.. Enumerable.Range(0, 20).Select(i => $"m{i}")];
        PartActions.Apply(parts, "mv-add-1");
        Assert.Equal(PartMovement.MaxPerPart, part.Movements.Count);
        Assert.Equal(PartMovement.MaxPerPart, part.Reps.Count);
    }

    [Fact]
    public void Reps_move_and_go_with_their_line()
    {
        var part = new PartForm { Type = "amrap", Movements = ["a", "b", "c"], Reps = ["1", "2", "3"] };
        var parts = new List<PartForm> { part };

        PartActions.Apply(parts, "mv-up-1-3");
        Assert.Equal(["1", "3", "2"], part.Reps);
        PartActions.Apply(parts, "mv-remove-1-1");
        Assert.Equal(["c", "b"], part.Movements);
        Assert.Equal(["3", "2"], part.Reps);
    }

    [Fact]
    public async Task The_saved_movements_show_in_order_on_the_detail_and_come_back_on_edit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, pullUp) = (await Id("thruster"), await Id("pull-up"));

        var response = await Save(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Description", "Fran"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "4"), ("Parts[0].TimeSec", "10"), ("Parts[0].Movements[0]", thruster), ("Parts[0].Movements[1]", pullUp)]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = response.Headers.Location!.OriginalString;
        var part = (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal(["Thruster", "Pull-up"], part.QuerySelectorAll(".movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
        Assert.Equal("Fran", part.QuerySelector(".wod-line")!.TextContent);

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal([thruster, pullUp], edit.QuerySelectorAll("#p1-mv input[type=hidden][name*='.Movements[']").Select(i => i.GetAttribute("value")!));
    }

    [Fact]
    public async Task Editing_changes_the_movements_and_deleting_the_session_removes_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, pullUp) = (await Id("thruster"), await Id("pull-up"));
        var detail = (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "Mix"), ("Parts[0].Rounds", "3"), ("Parts[0].Movements[0]", thruster)])).Headers.Location!.OriginalString;

        var edited = await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "Mix"), ("Parts[0].Rounds", "3"), ("Parts[0].Movements[0]", pullUp), ("Parts[0].Movements[1]", thruster)], Html.EditPath(detail));

        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        Assert.Equal(2, await Count());
        var lines = (await (await browser.Get(detail)).ReadHtml()).QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent);
        Assert.Equal(["Pull-up", "Thruster"], lines);

        await Save(browser, [], Html.DeletePath(detail));
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task Unknown_ids_are_ignored_so_the_part_still_needs_its_text_or_a_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var refused = await (await Save(browser, [("Parts[0].Type", "emom"), ("Parts[0].IntervalCount", "10"), ("Parts[0].Result", "all"), ("Parts[0].Movements[0]", Guid.NewGuid().ToString())])).ReadHtml();
        Assert.Equal(["#p1-desc"], refused.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Empty(refused.QuerySelectorAll("#p1-mv ol li"));

        var saved = await Save(browser, [("Parts[0].Type", "emom"), ("Parts[0].IntervalCount", "10"), ("Parts[0].Result", "all"), ("Parts[0].Description", "Burpees"), ("Parts[0].Movements[0]", Guid.NewGuid().ToString())]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task A_wod_of_lines_with_reps_saves_without_text_shows_reps_first_and_comes_back_on_edit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (toes, snatch) = (await Id("burpee"), await Id("power snatch"));

        var response = await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", toes), ("Parts[0].Reps[0]", "10"), ("Parts[0].Movements[1]", snatch), ("Parts[0].Reps[1]", ""), ("Parts[0].Movements[2]", toes), ("Parts[0].Reps[2]", "5")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = response.Headers.Location!.OriginalString;
        var part = (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal(["10 Burpee", "Power snatch", "5 Burpee"], part.QuerySelectorAll(".movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
        Assert.Null(part.QuerySelector(".wod-line"));

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal(["10", "", "5"], edit.QuerySelectorAll("#p1-mv ol input[name$='Reps[0]'], #p1-mv ol input[name$='Reps[1]'], #p1-mv ol input[name$='Reps[2]']").Select(i => i.GetAttribute("value") ?? ""));
    }

    [Fact]
    public async Task Reps_out_of_range_are_refused_with_a_message_on_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "1000")])).ReadHtml();

        Assert.Equal(["#p1-mv1-reps"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Indique de 1 à 999 reps, ou laisse vide.", page.QuerySelector("#p1-mv1-reps-err")!.TextContent);
        Assert.Equal("1000", page.QuerySelector("#p1-mv1-reps")!.GetAttribute("value"));
    }

    [Fact]
    public async Task An_added_line_starts_with_10_reps_and_one_quantity_with_the_movements_defaults()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        string[] added = [await Id("run"), await Id("burpee"), await Id("power snatch"), await Id("echo bike"), await Id("devil press")];

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), .. added.Select((id, i) => ($"Parts[0].Add[{i}]", id)), ("Action", "mv-add-1")]);

        var titles = page.QuerySelectorAll("#p1-mv ol .row-title").Select(t => t.TextContent).ToList();
        Assert.Equal(5, titles.Count);
        var line = titles.IndexOf("Run") + 1;
        // #173: a barbell or bell load has no selector, its unit is a hidden kg.
        string Unit(string name) => page.QuerySelector($"#p1-mv{titles.IndexOf(name) + 1}-q1-unit") switch
        {
            IHtmlSelectElement select => select.Value!,
            var hidden => hidden!.GetAttribute("value")!,
        };
        string? Reps(string name) => page.QuerySelector($"#p1-mv{titles.IndexOf(name) + 1}-reps")?.GetAttribute("value");
        Assert.Equal(["m", "", "kg", "cal", "kg"], Names.Select(Unit));
        Assert.Equal(["10", "10", "10", null, "10"], Names.Select(Reps));
        Assert.Equal("10", page.QuerySelector($"#p1-mv{titles.IndexOf("Echo bike") + 1}-q1-value")!.GetAttribute("value"));
        Assert.Equal("12,5", page.QuerySelector($"#p1-mv{titles.IndexOf("Devil press") + 1}-q1-value input[checked]")!.GetAttribute("value"));
        Assert.Null(page.QuerySelector($"#p1-mv{line}-q1-value")!.GetAttribute("value"));
        Assert.Empty(page.QuerySelectorAll("#p1-mv input[placeholder]:not([id$='-reps'][placeholder='1:00'])"));
        Assert.Empty(page.QuerySelectorAll("#p1-mv button[value^='mv-q']"));
        Assert.All(Enumerable.Range(1, 5), l => Assert.Single(page.QuerySelectorAll($"#p1-mv [id='p1-mv{l}-q1-unit']")));
    }

    [Theory]
    [InlineData("row erg")]
    [InlineData("ski erg")]
    [InlineData("bike erg")]
    [InlineData("echo bike")]
    public async Task A_cardio_machine_counted_in_calories_has_no_reps(string machine)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Id(machine);

        var form = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", id), ("Parts[0].Movements[1]", await Id("double under")), ("Action", "mv-open-1")]);
        Assert.Null(form.QuerySelector("#p1-mv1-reps"));
        Assert.NotNull(form.QuerySelector("#p1-mv2-reps"));

        var detail = (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", id), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "500")])).Headers.Location!.OriginalString;
        Assert.EndsWith("– 500 m", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("12", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_empty_value_saves_no_quantity_but_a_value_without_a_unit_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var wallBall = await Id("wall ball");
        (string, string)[] part = [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", wallBall), ("Parts[0].Reps[0]", "10"), ("Parts[0].Qty[0].Line", "0")];

        var saved = await Save(browser, [.. part, ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "")]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("10 Wall ball", (await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);

        var refused = await (await Save(browser, [.. part, ("Parts[0].Qty[0].Unit", ""), ("Parts[0].Qty[0].Value", "9")])).ReadHtml();
        Assert.Equal("Choisis une unité.", refused.QuerySelector("#p1-mv1-q1-unit-err")!.TextContent);
    }

    [Fact]
    public async Task A_line_keeps_its_quantity_when_moved()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        string[] lines = [await Id("run"), await Id("burpee")];

        var moved = await Post(browser, [("Parts[0].Type", "amrap"), .. lines.Select((id, i) => ($"Parts[0].Movements[{i}]", id)), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "400"), ("Action", "mv-down-1-1")]);

        Assert.Equal("400", moved.QuerySelector("#p1-mv2-q1-value")!.GetAttribute("value"));
        Assert.Equal("", ((IHtmlSelectElement)moved.QuerySelector("#p1-mv1-q1-unit")!).Value);
        Assert.Null(moved.QuerySelector("#p1-mv1-q1-value")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_line_saved_with_several_quantities_keeps_its_first_when_edited()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", await Id("echo bike")), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cal"), ("Parts[0].Qty[0].Value", "15")])).Headers.Location!.OriginalString;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            // A line from before #120, with a second quantity.
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(
                "INSERT INTO part_movement_quantities (id, athlete_id, line_id, unit, value, pair) SELECT gen_random_uuid(), athlete_id, line_id, 'cal/h', 1000, false FROM part_movement_quantities",
                TestContext.Current.CancellationToken);
        }

        Assert.Equal("Echo bike – 15 cal – 1 000 cal/h", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent.Replace('\u202f', ' '));

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Single(edit.QuerySelectorAll("#p1-mv select"));
        Assert.Equal("cal", ((IHtmlSelectElement)edit.QuerySelector("#p1-mv1-q1-unit")!).Value);
        var form = (IHtmlFormElement)edit.QuerySelector("#session-form")!;
        var fields = form.Elements.OfType<IHtmlInputElement>().Where(e => e.Name is { Length: > 0 } && (e.Type is not ("radio" or "checkbox") || e.IsChecked)).Select(e => (e.Name!, e.Value))
            .Concat(form.Elements.OfType<IHtmlSelectElement>().Select(e => (e.Name!, e.Value ?? "")))
            .Concat(form.Elements.OfType<IHtmlTextAreaElement>().Select(e => (e.Name!, e.Value))).ToArray();
        var token = await browser.AntiforgeryToken(Html.EditPath(detail));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post(Html.EditPath(detail), token, [.. fields.Where(f => f.Item1 != "__RequestVerificationToken")])).StatusCode);
        Assert.Equal("Echo bike – 15 cal", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);
    }

    [Fact]
    public async Task Quantities_follow_the_reps_on_the_detail_and_come_back_on_edit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (snatch, echo) = (await Id("power snatch"), await Id("echo bike"));

        var response = await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", snatch), ("Parts[0].Reps[0]", "12"), ("Parts[0].Movements[1]", echo),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "25"),
            ("Parts[0].Qty[1].Line", "1"), ("Parts[0].Qty[1].Unit", "cal/h"), ("Parts[0].Qty[1].Value", "1000")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = response.Headers.Location!.OriginalString;
        var shown = (await (await browser.Get(detail)).ReadHtml()).QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent.Replace('\u202f', ' ')).ToList();
        Assert.Equal(["12 Power snatch – 25 kg", "Echo bike – 1 000 cal/h"], shown);

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal("cal/h", ((IHtmlSelectElement)edit.QuerySelector("#p1-mv2-q1-unit")!).Value);
        Assert.Equal("1000", edit.QuerySelector("#p1-mv2-q1-value")!.GetAttribute("value"));
        await using var scope = _app.Services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
    }

    // #173: a barbell, dumbbell or kettlebell load is in kg; a box keeps the choice, for its height.
    [Theory]
    [InlineData("power snatch", false)]
    [InlineData("devil press", false)]
    [InlineData("kb front lunge", false)]
    [InlineData("db box step-up", true)]
    [InlineData("wall ball", true)]
    public async Task Only_other_movements_than_barbell_and_bells_choose_their_unit(string movement, bool chooses)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id(movement)), ("Action", "mv-open-1")]);

        Assert.Equal(chooses, page.QuerySelector("#p1-mv select") is not null);
    }

    [Theory]
    [InlineData("devil press", true)]
    [InlineData("kb front lunge", true)]
    [InlineData("russian kettlebell swing", true)]
    [InlineData("farmer carry", false)]
    [InlineData("box step-up", false)]
    [InlineData("power snatch", false)]
    public async Task Only_a_dumbbell_or_kettlebell_kg_load_has_the_pair_switch(string movement, bool shown)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id(movement)), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Action", "mv-open-1")]);

        Assert.Equal(shown, page.QuerySelector("#p1-mv input[role=switch][name$='Qty[0].Pair']") is not null);
        if (shown)
        {
            var off = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id(movement)), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cal"), ("Action", "mv-open-1")]);
            Assert.Null(off.QuerySelector("#p1-mv input[role=switch]"));
        }
    }

    [Fact]
    public async Task A_pair_shows_as_two_times_one_bell_and_comes_back_on()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var devil = await Id("devil press");

        var detail = (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", devil), ("Parts[0].Reps[0]", "4"), ("Parts[0].Movements[1]", devil), ("Parts[0].Reps[1]", "4"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "12,5"), ("Parts[0].Qty[0].Pair", "true"),
            ("Parts[0].Qty[1].Line", "1"), ("Parts[0].Qty[1].Unit", "kg"), ("Parts[0].Qty[1].Value", "12,5")])).Headers.Location!.OriginalString;

        Assert.Equal(["4 Devil press – 2×12,5 kg", "4 Devil press – 12,5 kg"], (await (await browser.Get(detail)).ReadHtml()).QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.True(edit.QuerySelector("#p1-mv input[role=switch][name$='Qty[0].Pair']")!.HasAttribute("checked"));
        Assert.False(edit.QuerySelector("#p1-mv input[role=switch][name$='Qty[1].Pair']")!.HasAttribute("checked"));
    }

    [Fact]
    public async Task A_rest_line_has_a_duration_only_shows_as_rest_and_adds_no_muscles()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, rest) = (await Id("run"), await Id("rest"));

        var form = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Movements[0]", run), ("Parts[0].Movements[1]", rest), ("Action", "mv-open-1")]);
        Assert.Equal("1:00", form.QuerySelector("#p1-mv2-reps")!.GetAttribute("placeholder"));
        Assert.Null(form.QuerySelector("#p1-mv2-q1-unit"));
        Assert.NotNull(form.QuerySelector("#p1-mv1-q1-unit"));

        var detail = (await Save(browser, [("Parts[0].Type", "for_time"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "20"),
            ("Parts[0].Movements[0]", run), ("Parts[0].Reps[0]", ""), ("Parts[0].Movements[1]", rest), ("Parts[0].Reps[1]", "1:00"),
            ("Parts[0].Movements[2]", run), ("Parts[0].Reps[2]", ""), ("Parts[0].Movements[3]", rest), ("Parts[0].Reps[3]", "")])).Headers.Location!.OriginalString;

        var page = await (await browser.Get(detail)).ReadHtml();
        Assert.Equal(["Run", "Rest – 1:00", "Run", "Rest"], page.QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal("1:00", edit.QuerySelector("#p1-mv2-reps")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Rest_is_not_a_lift()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var lifts = await (await browser.Get("/lifts")).ReadHtml();

        Assert.DoesNotContain("Rest", lifts.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("box jump over", "cm", "50 60 75", "60")]
    [InlineData("db box step-up", "cm", "50 60 75", "60")]
    [InlineData("devil press", "kg", "10 12,5 15 17,5 20 22,5", "12,5")]
    [InlineData("db box step-up", "kg", "10 12,5 15 17,5 20 22,5", "12,5")]
    [InlineData("american kettlebell swing", "kg", "4 8 12 16 24 32", "12")]
    public async Task A_standard_quantity_offers_one_tap_values_with_the_default_chosen(string movement, string unit, string values, string chosen)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id(movement)), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", unit), ("Action", "mv-open-1")]);

        var radios = page.QuerySelectorAll("#p1-mv1-q1-value input[type=radio]");
        Assert.Equal(values, string.Join(' ', radios.Select(r => r.GetAttribute("value"))));
        Assert.Equal(chosen, Assert.Single(radios, r => r.HasAttribute("checked")).GetAttribute("value"));
        Assert.Null(page.QuerySelector("input[type=text]#p1-mv1-q1-value"));
    }

    [Theory]
    [InlineData("farmer carry", "kg")]
    [InlineData("wall ball", "kg")]
    [InlineData("devil press", "cm")]
    public async Task Other_quantities_are_typed(string movement, string unit)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id(movement)), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", unit), ("Action", "mv-open-1")]);

        Assert.NotNull(page.QuerySelector("input[type=text]#p1-mv1-q1-value"));
    }

    [Fact]
    public async Task Only_standard_values_are_accepted_but_a_value_saved_off_the_list_is_kept_as_a_choice()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var devil = await Id("devil press");
        (string, string)[] part = [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", devil), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "25")];

        var refused = await (await Save(browser, part)).ReadHtml();
        Assert.Equal("Choisis une des valeurs proposées.", refused.QuerySelector("#p1-mv1-q1-value-err")!.TextContent);

        var kept = await Save(browser, [.. part, ("Parts[0].Qty[0].Original", "25")]);
        Assert.Equal(HttpStatusCode.Redirect, kept.StatusCode);
        var edit = await (await browser.Get(Html.EditPath(kept.Headers.Location!.OriginalString))).ReadHtml();
        var radios = edit.QuerySelectorAll("#p1-mv1-q1-value input[type=radio]");
        Assert.Equal("10 12,5 15 17,5 20 22,5 25", string.Join(' ', radios.Select(r => r.GetAttribute("value"))));
        Assert.Equal("25", Assert.Single(radios, r => r.HasAttribute("checked")).GetAttribute("value"));

        var other = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", devil), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Action", "mv-open-1")]);
        Assert.Equal(6, other.QuerySelectorAll("#p1-mv1-q1-value input[type=radio]").Length);
    }

    [Fact]
    public async Task A_refused_quantity_says_why_on_its_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", await Id("burpee broad jump")),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cm"), ("Parts[0].Qty[0].Value", "250")])).ReadHtml();

        Assert.Equal(["#p1-mv1-q1-value"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Plus de 0, jusqu'à 500 kg ou 200 cm.", page.QuerySelector("#p1-mv1-q1-value-err")!.TextContent);
    }

    [Fact]
    public async Task More_than_fifteen_movements_are_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var ids = await Ids(16);

        var page = await (await Save(browser, [("Parts[0].Type", "free_form"), ("Parts[1].Type", "amrap"), ("Parts[1].DurationMin", "10"), ("Parts[1].Description", "x"), ("Parts[1].Rounds", "1"), ("Parts[0].Description", "x"), .. ids.Select((id, i) => ($"Parts[1].Movements[{i}]", id))])).ReadHtml();

        Assert.Equal(["#p2-mv"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Une partie liste 15 mouvements au plus.", page.QuerySelector("#p2-mv-err")!.TextContent);
    }

    [Theory]
    [InlineData("free_form")]
    [InlineData("strength")]
    public async Task Free_form_and_strength_parts_have_no_movement_list(string type)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        // #78: the list is in the page for every type, in a block CSS shows only for AMRAP, For Time and EMOM.
        var page = await Post(browser, [("Parts[0].Type", type), ("Parts[1].Type", ""), ("Action", "mv-open-1")]);

        Assert.Equal(type, page.PartTypes().First());
        Assert.NotNull(page.QuerySelector("#partie-1 .if-scored #p1-mv"));
    }

    [Fact]
    public Task Another_athletes_part_movements_are_isolated() =>
        _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var detail = (await Save(athleteA, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "Mix"), ("Parts[0].Rounds", "3"), ("Parts[0].Movements[0]", await Id("burpee"))])).Headers.Location!.OriginalString;
            return new IsolationCase(
                [(HttpMethod.Get, Html.EditPath(detail))],
                async owner => Assert.Contains("Burpee", (await (await owner.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines")!.TextContent, StringComparison.Ordinal));
        });

    private static string Squash(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Theory]
    // "db" also matches Dead bug: the search key drops the space.
    [InlineData("db", 17)]
    [InlineData("kb", 11)]
    [InlineData("box", 15)]
    public async Task The_dumbbell_kettlebell_and_box_versions_are_found_by_their_prefix(string query, int count)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", query), ("Action", "mv-search-1")]);

        Assert.Equal(count, page.QuerySelectorAll("#p1-pick li[data-key]:not([hidden])").Length);
    }

    [Fact]
    public void The_search_key_drops_case_accents_hyphens_and_spaces()
    {
        Assert.Equal("elevationlaterale", MovementChoices.SearchKey(" Élévation-Latérale "));
        Assert.Equal("chesttobarpullup", MovementChoices.SearchKey("Chest-to-bar pull-up"));
    }

    // #83: the picker sends every movement with its search key, hides those the search leaves out, and keeps
    // their ticks; the texts the script fills in come from the server with their slots.
    [Fact]
    public async Task The_picker_sends_every_movement_for_the_script_and_keeps_ticks_the_search_hides()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var thruster = await Id("thruster");

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "pull"), ("Parts[0].Add[0]", thruster), ("Action", "mv-search-1")]);

        var picker = page.QuerySelector("#p1-pick[data-live-filter]")!;
        Assert.Equal(127, picker.QuerySelectorAll("li[data-key]").Length);
        Assert.Equal("chesttobarpullup", picker.QuerySelector("li:has(input[data-name='Chest-to-bar pull-up'])")!.GetAttribute("data-key"));
        var hiddenThruster = picker.QuerySelector($"li[hidden] input[value='{thruster}']")!;
        Assert.True(hiddenThruster.HasAttribute("checked"));
        Assert.Equal("Ajouter la sélection (1)", picker.QuerySelector("[data-add-label]")!.TextContent);
        Assert.Equal("Dont 1 mouvement coché et masqué par la recherche : Thruster.", picker.QuerySelector("[data-hidden-ticks]:not([hidden])")!.TextContent);
        Assert.Equal("{0} mouvements sur {1} contiennent « {2} ».", picker.GetAttribute("data-text-other"));
        Assert.Equal("Ajouter la sélection ({0})", picker.GetAttribute("data-text-add-count"));
        Assert.NotNull(picker.QuerySelector("button[data-search][value='mv-search-1']"));
        Assert.Equal("La liste se filtre pendant que tu tapes.", picker.QuerySelector("#p1-q-hint[hidden]")!.TextContent);
        Assert.Equal("p1-q-hint", picker.QuerySelector("input#p1-q")!.GetAttribute("aria-describedby"));
    }

    [Fact]
    public async Task A_tick_hidden_by_the_search_is_still_added()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var thruster = await Id("thruster");

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "pull"), ("Parts[0].Add[0]", thruster), ("Action", "mv-add-1")]);

        Assert.Equal(["Thruster"], page.QuerySelectorAll("#p1-mv ol .row-title").Select(t => t.TextContent));
    }

    // A cal machine line has no reps input: the lines after it must keep their reps all the same.
    [Fact]
    public async Task Reps_after_a_line_without_a_reps_field_are_saved_and_can_be_edited()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (bike, chestToBar, pullUp) = (await Id("bike erg"), await Id("chest-to-bar pull-up"), await Id("pull-up"));
        var form = await Post(browser, [("Parts[0].Type", "emom"), ("Parts[0].IntervalCount", "10"), ("Parts[0].Result", "all"), ("Parts[0].Picking", "true"), ("Parts[0].Add", bike), ("Parts[0].Add", chestToBar), ("Parts[0].Add", pullUp), ("Action", "mv-add-1")]);

        var created = await Save(browser, TypeReps(form, "8", "6"));

        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var edit = Html.EditPath(created.Headers.Location!.OriginalString);
        Assert.Equal(["8", "6"], RepsShown(await (await browser.Get(edit)).ReadHtml()));

        var edited = await Save(browser, TypeReps(await (await browser.Get(edit)).ReadHtml(), "7", "5"), edit);

        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        Assert.Equal(["7", "5"], RepsShown(await (await browser.Get(edit)).ReadHtml()));
    }

    private static IEnumerable<string?> RepsShown(IHtmlDocument page) =>
        page.QuerySelectorAll("#p1-mv .line-reps input").Select(i => i.GetAttribute("value"));

    [Fact]
    public async Task A_line_saved_without_a_value_can_be_given_one_when_edited()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Save(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"), ("Parts[0].Movements[0]", await Id("wall ball"))]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var page = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();

        Assert.NotNull(page.QuerySelector("#p1-mv1-q1-value"));
    }

    /// <summary>The fields a browser would post from the page, with <paramref name="reps"/> typed in its reps inputs.</summary>
    private static (string, string)[] TypeReps(IHtmlDocument page, params string[] reps)
    {
        var inputs = page.QuerySelectorAll("#p1-mv .line-reps input").Cast<IHtmlInputElement>().ToList();
        Assert.Equal(reps.Length, inputs.Count);
        for (var i = 0; i < reps.Length; i++)
        {
            inputs[i].Value = reps[i];
        }

        return [.. page.QuerySelectorAll("form input[name], form textarea[name], form select[name]")
            .Where(e => e.GetAttribute("name") is not ("__RequestVerificationToken" or "Date")
                && e is not IHtmlInputElement { Type: "radio" or "checkbox", IsChecked: false })
            .Select(e => (e.GetAttribute("name")!, e switch
            {
                IHtmlInputElement input => input.Value,
                IHtmlTextAreaElement area => area.Value,
                _ => ((IHtmlSelectElement)e).Value!,
            }))];
    }

    private static readonly string[] Names = ["Run", "Burpee", "Power snatch", "Echo bike", "Devil press"];

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) => await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields, string path = "/sessions/new")
    {
        var token = await browser.AntiforgeryToken(path.EndsWith("/delete", StringComparison.Ordinal) ? path : "/sessions/new");
        return await browser.Post(path, token, path.EndsWith("/delete", StringComparison.Ordinal) ? fields : [("Date", "2026-12-03"), .. fields]);
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }

    private async Task<List<string>> Ids(int count)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var ids = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => !m.IsLift).OrderBy(m => m.NameKey).Take(count).Select(m => m.Id).ToListAsync(TestContext.Current.CancellationToken);
        return [.. ids.Select(i => i.ToString())];
    }

    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM part_movements").SingleAsync(TestContext.Current.CancellationToken);
    }
}
