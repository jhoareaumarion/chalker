using System.Net;
using System.Text;
using System.Text.Json;
using AngleSharp.Html.Dom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #425: a photo of the whiteboard fills the session form; nothing is saved and the photo is not kept (ADR 0041).
public sealed class PhotoImportTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ReaderStub _reader = new();
    private readonly ChalkerFactory _app = new(postgres);

    public async ValueTask InitializeAsync() => await _app.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _reader.Dispose();
    }

    [Fact]
    public async Task The_board_fills_the_form_and_nothing_is_saved()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var response = await Upload(browser, Jpeg(DateTime.MinValue));

        var page = await response.ReadHtml();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var descriptions = page.QuerySelectorAll("textarea[name$='.Description']").Select(t => t.TextContent.Trim()).ToList();
        Assert.Equal(["AMRAP 12'\n10 pull-ups\nRx 43/30 lb", "Renfo: 3 x 10 rowing"], descriptions);
        var request = Assert.Single(_reader.Requests);
        Assert.Equal("Bearer test-key", request.Authorization);
        Assert.Equal("https://llm.test/v1/chat/completions", request.Uri);
        Assert.Contains("data:image/jpeg;base64,", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"gemini-flash\"", request.Body, StringComparison.Ordinal);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("[data-session-list] > *"));
    }

    // #462, ADR 0041: a part read from the photo is saved as such, with the block's text as read.
    [Fact]
    public async Task A_part_read_from_the_photo_is_saved_with_the_text_read_and_keeps_it_when_edited()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());
        var fields = Fields(await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml())
            .Select(f => f.Name switch
            {
                "Parts[0].Description" => (f.Name, "Edited before saving"),
                "Parts[0].DurationMin" => (f.Name, "12"),
                "Parts[0].Rounds" => (f.Name, "5"),
                // The Renfo block becomes a Free-form part.
                "Parts[1].Type" => (f.Name, "free_form"),
                _ => f,
            })
            .ToList();
        fields.AddRange([("Parts[2].Type", "free_form"), ("Parts[2].Description", "Added by hand")]);
        var token = await browser.AntiforgeryToken("/sessions/new");

        var saved = await browser.Post("/sessions/new", token, [.. fields]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        const string read = "image:AMRAP 12'\n10 pull-ups\nRx 43/30 lb";
        Assert.Equal([read, "manual:", "manual:"], await Sources());

        var edit = Html.EditPath(saved.Headers.Location!.OriginalString);
        var changed = Fields(await (await browser.Get(edit)).ReadHtml())
            .Select(f => f.Name switch { "Parts[0].Description" => (f.Name, "Edited after saving"), "Parts[0].Rounds" => (f.Name, "6"), _ => f })
            .ToList();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post(edit, token, [.. changed])).StatusCode);
        Assert.Equal([read, "manual:", "manual:"], await Sources());

        var retyped = Fields(await (await browser.Get(edit)).ReadHtml())
            .Select(f => f.Name == "Parts[0].Type" ? (f.Name, "free_form") : f)
            .ToList();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post(edit, token, [.. retyped])).StatusCode);
        Assert.Equal(["manual:", "manual:", "manual:"], await Sources());
    }

    /// <summary>The fields of the session form as a browser would send them unchanged.</summary>
    private static IEnumerable<(string Name, string Value)> Fields(IHtmlDocument page)
    {
        foreach (var element in page.QuerySelectorAll("#session-form input[name], #session-form textarea[name], #session-form select[name]"))
        {
            var name = element.GetAttribute("name")!;
            switch (element)
            {
                case IHtmlInputElement { Type: "radio" or "checkbox" } box when !box.IsChecked:
                case IHtmlInputElement { Type: "hidden" } when name == "__RequestVerificationToken":
                    break;
                case IHtmlInputElement input:
                    yield return (name, input.Value);
                    break;
                case IHtmlTextAreaElement area:
                    yield return (name, area.Value);
                    break;
                case IHtmlSelectElement select:
                    yield return (name, select.Value ?? "");
                    break;
            }
        }
    }

    /// <summary>The origin of every saved part, by position: <c>kind:text</c>.</summary>
    private async Task<List<string>> Sources()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<string>("SELECT source_kind || ':' || coalesce(source_text, '') AS \"Value\" FROM session_parts ORDER BY position")
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Each_block_becomes_a_part_of_its_type_with_the_parameters_that_fit()
    {
        _reader.Completion = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        content = JsonSerializer.Serialize(new
                        {
                            blocks = new object[]
                            {
                                new { kind = "amrap", text = "AMRAP 12", durationMinutes = 12 },
                                new { kind = "for_time", text = "21-15-9", capMinutes = 9999 },
                                new { kind = "emom", text = "E2MOM 10", intervalSeconds = 120, intervalCount = 5 },
                                new { kind = "strength", text = "Back squat 5x5" },
                                new { kind = "renfo", text = "Gainage" },
                                new { kind = "weird", text = "Autre" },
                            },
                        }),
                    },
                },
            },
        });
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        string Value(string name) => page.QuerySelector($"[name='{name}']")!.GetAttribute("value") ?? "";
        Assert.Equal(["amrap", "for_time", "emom", "strength", "accessory", "free_form"], Enumerable.Range(0, 6).Select(i => page.QuerySelector($"input[name='Parts[{i}].Type']:checked")!.GetAttribute("value")!));
        Assert.Equal("12", Value("Parts[0].DurationMin"));
        Assert.Equal("", Value("Parts[1].CapMin"));
        Assert.Equal(("120", "5"), (Value("Parts[2].IntervalSeconds"), Value("Parts[2].IntervalCount")));
        Assert.Equal("Back squat 5x5", page.QuerySelector("[name='Parts[3].Note']")!.GetAttribute("value") ?? page.QuerySelector("[name='Parts[3].Note']")!.TextContent);
        Assert.Equal("Autre", page.QuerySelector("textarea[name='Parts[5].Description']")!.TextContent.Trim());
    }

    private static readonly int[] Triple = [21, 15, 9];
    private static readonly int[] Seven = [7];
    private static readonly int[] Ten = [10];
    private static readonly int[] EightSeven = [8, 7];
    private static readonly int[] Five = [5];

    private static string Board(params object[] movements) => JsonSerializer.Serialize(new
    {
        choices = new[]
        {
            new
            {
                message = new
                {
                    content = JsonSerializer.Serialize(new { blocks = new object[] { new { kind = "amrap", text = "AMRAP 12\n21-15-9 thrusters, tractions, zorglub", durationMinutes = 12, movements } } }),
                },
            },
        },
    });

    private static string ScoredBoard(string kind, object athlete, params object[] movements) => JsonSerializer.Serialize(new
    {
        choices = new[]
        {
            new
            {
                message = new
                {
                    content = JsonSerializer.Serialize(new { blocks = new object[] { new { kind, text = "WOD", durationMinutes = 12, capMinutes = 12, movements, athlete } } }),
                },
            },
        },
    });

    [Fact]
    public async Task My_score_and_my_load_are_taken_from_the_entry_with_my_first_name()
    {
        _reader.Completion = ScoredBoard("amrap", new { label = "zoe", count = 1, score = new { rounds = 5, extraReps = 12, loads = new[] { new { movement = "Thrusters", loadKg = 43 } } } }, new { name = "Thrusters", reps = Seven }, new { name = "tractions", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(("5", "12"), (page.QuerySelector("[name='Parts[0].Rounds']")!.GetAttribute("value"), page.QuerySelector("[name='Parts[0].ExtraReps']")!.GetAttribute("value")));
        // #521: the extra reps go over the tiles of the last round in line order, each up to its line's count.
        Assert.Equal(["7", "5"], page.QuerySelectorAll("[name^='Parts[0].LastRound[']").Select(t => t.GetAttribute("value")));
        Assert.Equal("12", page.QuerySelector("#p1-extra")!.TextContent);
        Assert.Equal("43", page.QuerySelector("[name='Parts[0].Qty[0].Value']")!.GetAttribute("value"));
        Assert.NotEqual("43", page.QuerySelector("[name='Parts[0].Qty[1].Value']")?.GetAttribute("value"));
        Assert.Equal("The athlete's first name: Zoé", JsonElement.Parse(_reader.Requests.Single().Body).GetProperty("messages")[1].GetProperty("content")[0].GetProperty("text").GetString());
    }

    // #521: extra reps that do not fit in one round leave the tiles empty, and the last round at 0.
    [Fact]
    public async Task Extra_reps_read_beyond_one_round_leave_the_tiles_empty()
    {
        _reader.Completion = ScoredBoard("amrap", new { label = "zoe", count = 1, score = new { rounds = 5, extraReps = 15 } }, new { name = "Thrusters", reps = Seven }, new { name = "tractions", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal([null, null], page.QuerySelectorAll("[name^='Parts[0].LastRound[']").Select(t => t.GetAttribute("value")));
        Assert.Equal("0", page.QuerySelector("#p1-extra")!.TextContent);
        Assert.True(page.QuerySelector("#p1-lr-partial")!.HasAttribute("checked"));
    }

    [Fact]
    public async Task A_finished_For_Time_fills_the_time()
    {
        _reader.Completion = ScoredBoard("for_time", new { label = "Zoé", count = 1, score = new { timeSeconds = 485 } });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(("8", "5"), (page.QuerySelector("[name='Parts[0].TimeMin']")!.GetAttribute("value"), page.QuerySelector("[name='Parts[0].TimeSec']")!.GetAttribute("value")));
    }

    // #749: « cap+15 » on the board is 15 reps missing.
    [Fact]
    public async Task A_capped_For_Time_fills_the_reps_missing()
    {
        _reader.Completion = ScoredBoard("for_time", new { label = "Zoé", count = 1, score = new { capped = true, repsMissing = 15 } });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.True(page.QuerySelector("#p1-out-capped")!.HasAttribute("checked"));
        Assert.Equal("15", page.QuerySelector("[name='Parts[0].RepsMissing']")!.GetAttribute("value"));
        Assert.Contains("repsMissing 15", JsonElement.Parse(_reader.Requests.Single().Body).GetProperty("messages")[0].GetProperty("content").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Zoé", 2)]
    [InlineData("Lucas", 1)]
    public async Task A_name_found_several_times_or_not_mine_leaves_the_score_empty(string label, int count)
    {
        _reader.Completion = ScoredBoard("amrap", new { label, count, score = new { rounds = 9, extraReps = 3 } });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal("0", page.QuerySelector("[name='Parts[0].Rounds']")!.GetAttribute("value"));
    }

    private static string TextBoard(string text, object? athlete, params object[] movements) => JsonSerializer.Serialize(new
    {
        choices = new[]
        {
            new { message = new { content = JsonSerializer.Serialize(new { blocks = new object[] { new { kind = "amrap", text, durationMinutes = 12, movements, athlete } } }) } },
        },
    });

    [Fact]
    public async Task Abbreviations_are_linked_to_the_movement_they_stand_for()
    {
        _reader.Completion = TextBoard("AMRAP 12", null, new { name = "T2B", reps = Seven }, new { name = "DU", reps = Seven }, new { name = "HSPU", reps = Seven }, new { name = "single", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(["Toes-to-bar", "Double under", "Handstand push-up", "Single under"], page.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
    }

    [Fact]
    public async Task A_name_is_cleaned_and_a_max_movement_has_no_reps()
    {
        _reader.Completion = TextBoard("EMOM 3\nMin 1) Max DOUBLE UNDERS\nMin 2) Max Blorp (gauche)", null, new { name = "Max DOUBLE UNDERS", reps = Seven, max = true }, new { name = "Max Blorp (gauche)", reps = Seven, max = true, side = "left" });
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(["Double under"], page.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
        Assert.Equal(["Blorp"], page.QuerySelectorAll("#p1-unk li > p > strong").Select(n => n.TextContent));
        Assert.DoesNotContain(page.QuerySelectorAll("li.mv-item input").OfType<AngleSharp.Html.Dom.IHtmlInputElement>(), i => i.Name?.Contains("Reps", StringComparison.Ordinal) == true && i.Value == "7");
        Assert.Empty(page.QuerySelectorAll("#p1-unk input[name$='Reps'][value='7']"));
    }

    [Fact]
    public async Task PU_is_chosen_from_the_context_else_flagged_with_its_meanings_offered()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        _reader.Completion = TextBoard("AMRAP 12\nPU\nToes to bar", null, new { name = "PU", reps = Seven }, new { name = "T2B", reps = Seven });
        var clear = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();
        Assert.Equal(["Pull-up", "Toes-to-bar"], clear.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));

        _reader.Completion = TextBoard("AMRAP 12\n7 PU", null, new { name = "PU", reps = Seven });
        var vague = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();
        Assert.Empty(vague.QuerySelectorAll("li.mv-item"));
        Assert.Equal(["Pull-up", "Push-up"], vague.QuerySelectorAll("#p1-unk optgroup[label='Peut-être'] option").Select(o => o.TextContent));
        Assert.Null(vague.QuerySelector("#p1-unk button[value^='mv-unk-create']"));
    }

    [Fact]
    public async Task An_adaptation_next_to_my_score_replaces_the_movement()
    {
        _reader.Completion = TextBoard("AMRAP 12", new { label = "Zoé", count = 1, score = new { rounds = 4, adaptations = new[] { new { movement = "pull-ups", replacement = "box pull-up" } } } }, new { name = "pull-ups", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(["Box pull-up"], page.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
    }

    private static string EmomBoard(object? athlete, object[]? movements = null) => JsonSerializer.Serialize(new
    {
        choices = new[]
        {
            new
            {
                message = new
                {
                    content = JsonSerializer.Serialize(new
                    {
                        blocks = new object[]
                        {
                            new
                            {
                                kind = "emom",
                                text = "EMOM 15 min\nMin 1) Max double unders\nMin 2) Max thrusters\nMin 3) Max bar muscle-ups",
                                intervalSeconds = 60,
                                intervalCount = 15,
                                movements = movements ?? new object[] { new { name = "double unders", max = true }, new { name = "thrusters", max = true }, new { name = "bar muscle-ups", max = true } },
                                athlete,
                            },
                        },
                    }),
                },
            },
        },
    });

    // #490, #520: an EMOM in max reps, scored by the total written next to my first name.
    [Fact]
    public async Task The_total_of_reps_next_to_my_name_fills_the_emom_result_and_is_said_under_it()
    {
        _reader.Completion = EmomBoard(new { label = "Zoé", count = 1, score = new { totalReps = 399, allIntervals = false, intervalsCompleted = 12, loads = new[] { new { movement = "thrusters", loadKg = 6 } }, adaptations = new[] { new { movement = "bar muscle-ups", replacement = "pull-ups" } } } });
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal("399", page.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.Equal("Lu à côté de « Zoé » : 399 reps, 6 kg, pull-ups.", page.QuerySelector("#p1-res-hint")!.TextContent);
        Assert.Contains("p1-res-hint", page.QuerySelector("#p1-totalreps")!.GetAttribute("aria-describedby"), StringComparison.Ordinal);
        // The intervals held the reading may still give are not read any more (#520).
        Assert.Empty(page.QuerySelectorAll("input[name='Parts[0].Result'], input[name='Parts[0].IntervalsCompleted']"));
        Assert.Contains("\"totalReps\":null", JsonElement.Parse(_reader.Requests.Single().Body).GetProperty("messages")[0].GetProperty("content").GetString(), StringComparison.Ordinal);

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. Fields(page)]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal("399 reps", line.Closest("li.card")!.QuerySelector(".score-hero .num")!.TextContent);
    }

    // #520: without a total read, the result starts as the sum of the sets read.
    [Fact]
    public async Task Without_a_total_next_to_my_name_the_emom_result_is_the_sum_of_the_sets()
    {
        _reader.Completion = EmomBoard(new { label = "Zoé", count = 1, score = new { allIntervals = true } }, [new { name = "thrusters", reps = Ten }, new { name = "burpees", reps = EightSeven }]);
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal("25", page.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.NotNull(page.QuerySelector("#p1-totalreps-info[hidden]"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100000)]
    public async Task A_total_out_of_range_or_not_mine_is_left_empty_without_a_hint(int total)
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member() with { GivenName = "Zoé" });

        _reader.Completion = EmomBoard(new { label = "Zoé", count = 1, score = new { totalReps = total } });
        var outOfRange = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();
        Assert.Null(outOfRange.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.Null(outOfRange.QuerySelector("#p1-res-hint"));

        _reader.Completion = EmomBoard(new { label = "Lucas", count = 1, score = new { totalReps = 399 } });
        var notMine = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();
        Assert.Null(notMine.QuerySelector("#p1-totalreps")!.GetAttribute("value"));
        Assert.Null(notMine.QuerySelector("#p1-res-hint"));
    }

    [Fact]
    public async Task Movements_are_lines_of_the_catalogue_and_the_unknown_ones_are_flagged()
    {
        _reader.Completion = Board(
            new { name = "Thrusters", reps = Triple, loadKg = 43 },
            new { name = "tractions", reps = Triple },
            new { name = "Zorglub", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Equal(["Thruster", "Pull-up"], page.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
        Assert.Contains("Zorglub", page.QuerySelector("#p1-unk")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("AMRAP 12", page.QuerySelector("textarea[name='Parts[0].Description']")!.TextContent, StringComparison.Ordinal);
        var sets = page.QuerySelectorAll("input[name='Parts[0].MoreSets[0].Reps'], input[name='Parts[0].MoreSets[1].Reps']").Select(i => i.GetAttribute("value"));
        Assert.Equal(["15", "9"], sets);
    }

    [Fact]
    public async Task The_session_cannot_be_saved_while_a_movement_is_unknown()
    {
        _reader.Completion = Board(new { name = "Zorglub", reps = Seven });
        var browser = await Configured().SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2020-01-02T10:00"), ("Parts[0].Type", "amrap"), ("Parts[0].Description", "x"), ("Parts[0].DurationMin", "12"),
            ("Parts[0].Unresolved[0].Name", "Zorglub"), ("Parts[0].Unresolved[0].Reps", "7"))).ReadHtml();

        Assert.Contains("encore inconnu", page.QuerySelector(".error-summary")!.TextContent, StringComparison.Ordinal);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("[data-session-list] > *"));
    }

    [Fact]
    public async Task An_unknown_movement_can_be_created_or_replaced()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var fields = new[] { ("Date", "2020-01-02T10:00"), ("Parts[0].Type", "amrap"), ("Parts[0].Description", "x"), ("Parts[0].DurationMin", "12"), ("Parts[0].Unresolved[0].Name", "Zorglub"), ("Parts[0].Unresolved[0].Reps", "7"), ("Parts[0].Unresolved[1].Name", "Blorp"), ("Parts[0].Unresolved[1].Reps", "5") };

        var created = await (await browser.Post("/sessions/new", token, [.. fields, ("Action", "mv-unk-create-1-0")])).ReadHtml();

        Assert.Equal(["Zorglub"], created.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
        var remaining = created.QuerySelector("#p1-unk")!;
        Assert.Equal(["Blorp"], remaining.QuerySelectorAll("li > p > strong").Select(n => n.TextContent));

        var burpee = remaining.QuerySelectorAll("option").First(o => o.TextContent == "Burpee").GetAttribute("value")!;
        var replaced = await (await browser.Post("/sessions/new", token, [("Date", "2020-01-02T10:00"), ("Parts[0].Type", "amrap"), ("Parts[0].Description", "x"), ("Parts[0].DurationMin", "12"),
            ("Parts[0].Unresolved[0].Name", "Blorp"), ("Parts[0].Unresolved[0].Reps", "5"), ("Parts[0].Unresolved[0].Pick", burpee), ("Action", "mv-unk-swap-1-0")])).ReadHtml();

        Assert.Equal(["Burpee"], replaced.QuerySelectorAll("li.mv-item").Select(l => l.GetAttribute("data-name")));
        Assert.Null(replaced.QuerySelector("#p1-unk"));
    }

    [Fact]
    public void Every_alias_points_to_a_catalogue_movement()
    {
        var names = JsonElement.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../seed/movements.json"))).GetProperty("movements").EnumerateArray().Select(m => m.GetProperty("name").GetString()).ToHashSet();
        var aliases = Chalker.Web.Data.MovementAliases.Load();

        Assert.All(aliases.Targets, target => Assert.Contains(target, names));
    }

    [Fact]
    public async Task The_date_is_that_of_the_photo_else_today_and_never_in_the_future()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());
        var today = (await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml()).QuerySelector("#date")!.GetAttribute("value");

        var taken = new DateTime(2026, 11, 3, 18, 42, 7);
        var dated = (await (await Upload(browser, Jpeg(taken))).ReadHtml()).QuerySelector("#date")!.GetAttribute("value");
        var future = (await (await Upload(browser, Jpeg(new DateTime(2099, 1, 1, 8, 0, 0)))).ReadHtml()).QuerySelector("#date")!.GetAttribute("value");

        Assert.Equal("2026-11-03T18:42", dated);
        Assert.Equal(today, future);
        Assert.NotEqual(dated, today);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.OK)]
    public async Task A_reading_that_fails_says_so_above_an_empty_form(HttpStatusCode answer)
    {
        _reader.Answer = answer;
        _reader.Completion = "not json at all";
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Contains("n’a pas pu être lu", page.QuerySelector("[role=status].alert-warn")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(page.QuerySelectorAll("#session-form section.part-typed"));
    }

    [Fact]
    public async Task A_file_that_is_not_a_photo_is_not_sent_to_the_service()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await Upload(browser, Encoding.UTF8.GetBytes("hello"))).ReadHtml();

        Assert.Contains("n’est pas une photo", page.QuerySelector("[role=status].alert-warn")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(_reader.Requests);
    }

    [Fact]
    public async Task Reads_are_limited_per_athlete()
    {
        _app.Settings["Chalker:PhotoReading:ReadsPerHour"] = "1";
        var browser = await Configured().SignedInBrowser(StubUser.Member());
        await Upload(browser, Jpeg(DateTime.MinValue));

        var page = await (await Upload(browser, Jpeg(DateTime.MinValue))).ReadHtml();

        Assert.Contains("Trop de photos", page.QuerySelector("[role=status].alert-warn")!.TextContent, StringComparison.Ordinal);
        Assert.Single(_reader.Requests);
    }

    [Fact]
    public async Task Without_the_settings_there_are_no_photo_rows_and_the_handler_is_gone()
    {
        await using var bare = new ChalkerFactory(postgres);
        await bare.InitializeAsync();
        var browser = await bare.SignedInBrowser(StubUser.Member());

        Assert.Null((await (await browser.Get("/sessions/choose/wod")).ReadHtml()).QuerySelector("[data-photo-rows], input[type=file]"));
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(browser, Jpeg(DateTime.MinValue))).StatusCode);
    }

    [Fact]
    public async Task Disabled_by_the_flag_there_are_no_photo_rows_and_the_handler_is_gone()
    {
        var app = Configured();
        app.Settings["Chalker:PhotoReading:Enabled"] = "false";
        var browser = await app.SignedInBrowser(StubUser.Member());

        Assert.Null((await (await browser.Get("/sessions/choose/wod")).ReadHtml()).QuerySelector("[data-photo-rows], input[type=file]"));
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(browser, Jpeg(DateTime.MinValue))).StatusCode);
    }

    [Fact]
    public void The_flag_keeps_the_other_settings_validated_and_the_command_ignores_it()
    {
        var values = new Dictionary<string, string?>
        {
            ["Chalker:PhotoReading:BaseUrl"] = "https://llm.test",
            ["Chalker:PhotoReading:ApiKey"] = "k",
            ["Chalker:PhotoReading:Enabled"] = "false",
        };
        var reader = new SettingsReader(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        Assert.Null(reader.PhotoReading());
        Assert.NotNull(reader.PhotoReading(ignoreEnabled: true));

        values["Chalker:PhotoReading:BaseUrl"] = "ftp://nope";
        var bad = new SettingsReader(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        Assert.Null(bad.PhotoReading());
        Assert.Throws<SettingsException>(bad.ThrowIfInvalid);
    }

    [Fact]
    public async Task With_the_settings_Quel_WOD_has_the_two_photo_rows_hidden_until_the_script_shows_them()
    {
        var browser = await Configured().SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/choose/wod")).ReadHtml();

        var rows = page.QuerySelector("[data-photo-rows]")!;
        Assert.True(rows.HasAttribute("hidden"));
        Assert.Equal("Depuis le tableau", rows.QuerySelector("h2")!.TextContent);
        Assert.Equal(["Prendre le tableau en photo", "Choisir une photo"], rows.QuerySelectorAll(".row-title").Select(t => t.TextContent));
        Assert.Equal(2, rows.QuerySelectorAll("input[type=file]").Length);
        // A form with its own action gets no antiforgery token unless asked (the upload was refused with a 403 in production).
        Assert.All(rows.QuerySelectorAll("form[data-photo-form]"), f => Assert.NotNull(f.QuerySelector("input[name=__RequestVerificationToken]")));
        // The home page and the sessions list only link to the choice.
        Assert.Null((await (await browser.Get("/")).ReadHtml()).QuerySelector("main input[type=file], main dialog"));
        Assert.Null((await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main input[type=file], main dialog"));
    }

    [Fact]
    public void Half_a_configuration_is_refused()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:PhotoReading:BaseUrl"] = "https://llm.test",
        }).Build();
        var reader = new SettingsReader(config);

        Assert.Null(reader.PhotoReading());
        Assert.Throws<SettingsException>(reader.ThrowIfInvalid);
    }

    private ChalkerFactory Configured()
    {
        _app.Settings["Chalker:PhotoReading:BaseUrl"] = "https://llm.test";
        _app.Settings["Chalker:PhotoReading:ApiKey"] = "test-key";
        _app.PhotoService = _reader;
        return _app;
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient browser, byte[] photo)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        using var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        var file = new ByteArrayContent(photo);
        file.Headers.ContentType = new("image/jpeg");
        form.Add(file, "photo", "board.jpg");
        return await browser.PostAsync(new Uri("/sessions/new?handler=photo", UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    /// <summary>A minimal JPEG with an EXIF block holding <c>DateTimeOriginal</c>, or without one for <see cref="DateTime.MinValue"/>.</summary>
    private static byte[] Jpeg(DateTime taken)
    {
        var bytes = new List<byte> { 0xFF, 0xD8 };
        if (taken != DateTime.MinValue)
        {
            var text = Encoding.ASCII.GetBytes(taken.ToString("yyyy:MM:dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "\0");
            var tiff = new List<byte> { (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8 };
            tiff.AddRange([0, 1, 0x87, 0x69, 0, 4, 0, 0, 0, 1, 0, 0, 0, 26, 0, 0, 0, 0]); // IFD0: ExifIFD pointer to 26
            tiff.AddRange([0, 1, 0x90, 0x03, 0, 2, 0, 0, 0, 20, 0, 0, 0, 44, 0, 0, 0, 0]); // ExifIFD: DateTimeOriginal at 44
            tiff.AddRange(text);
            var payload = Encoding.ASCII.GetBytes("Exif\0\0").Concat(tiff).ToArray();
            bytes.AddRange([0xFF, 0xE1, (byte)((payload.Length + 2) >> 8), (byte)((payload.Length + 2) & 0xFF)]);
            bytes.AddRange(payload);
        }

        bytes.AddRange([0xFF, 0xDA, 0, 2, 0xFF, 0xD9]);
        return [.. bytes];
    }

    private sealed class ReaderStub : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.OK;

        public string Completion { get; set; } = JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content = "{\"blocks\":[{\"kind\":\"amrap\",\"text\":\"AMRAP 12'\\n10 pull-ups\\nRx 43/30 lb\"},{\"kind\":\"renfo\",\"text\":\"Renfo: 3 x 10 rowing\"}]}" } } },
        });

        public List<(string Uri, string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString() ?? "", await request.Content!.ReadAsStringAsync(cancellationToken)));
            return request.RequestUri.AbsolutePath.EndsWith("/token", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"jwt-1\",\"expires_in\":300}") }
                : new HttpResponseMessage(Answer) { Content = new StringContent(Completion) };
        }
    }
}
