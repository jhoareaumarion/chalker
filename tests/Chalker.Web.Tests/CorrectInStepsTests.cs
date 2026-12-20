using System.Globalization;
using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #767, ADR 0054: the page that corrects a session holds the steps, opened on it. What the script does is tested in a
// browser (Chalker.E2E.Tests/CorrectSessionTests.cs).
public class CorrectInStepsTests(PostgresServer postgres) : IAsyncLifetime
{
    /// <summary>A second part: a session is not made of rests alone.</summary>
    private static readonly (string, string)[] Other = [("Parts[1].Type", "free_form"), ("Parts[1].Description", "Course")];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    /// <summary>A part of each kind, by the fields that make it. "{Burpee}" stands for an id.</summary>
    public static TheoryData<string, string> Kinds => new()
    {
        { "AMRAP with a buy-in and its last round", "Type=amrap;DurationMin=12;Times=2;BuyIn[0]=0;Movements[0]={Row erg};Movements[1]={Wall ball};Movements[2]={Burpee};Reps[0]=;Reps[1]=15;Reps[2]=10;Qty[0].Line=0;Qty[0].Unit=cal;Qty[0].Value=15;Qty[1].Line=1;Qty[1].Unit=kg;Qty[1].Value=9;Qty[2].Line=2;Rounds=5;LastRoundState=partial;LastRound[0]=;LastRound[1]=15;LastRound[2]=4" },
        { "AMRAP with a total and an odd load", "Type=amrap;DurationMin=8;Movements[0]={DB Row};Reps[0]=12;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=17,5;Qty[0].Pair=true;Rounds=3;LastRoundState=total;ExtraReps=7" },
        { "AMRAP in max reps", "Type=amrap;DurationMin=8;Movements[0]={Burpee};Qty[0].Line=0;Rounds=0;LastRoundState=total;ExtraReps=77" },
        { "For Time of two blocks, capped", "Type=for_time;CapMin=15;BlockRounds[0]=3;BlockRounds[1]=2;BlockOf[0]=0;BlockOf[1]=1;Movements[0]={Box jump};Movements[1]={Run};Reps[0]=15;Qty[0].Line=0;Qty[0].Unit=cm;Qty[0].Value=60;Qty[1].Line=1;Qty[1].Unit=m;Qty[1].Value=400;Outcome=capped;RepsMissing=15" },
        { "For Time without a cap", "Type=for_time;Movements[0]={Burpee};Reps[0]=50;Qty[0].Line=0;Outcome=finished;TimeMin=8;TimeSec=42" },
        { "EMOM in turn", "Type=emom;IntervalCount=10;IntervalSeconds=60;Movements[0]={Burpee};Movements[1]={American kettlebell swing};Intervals[0].Line=0;Intervals[0].Value=0:30;Intervals[1].Line=1;Intervals[1].Value=0:30;Qty[0].Line=0;Qty[1].Line=1;Qty[1].Unit=kg;Qty[1].Value=24;TotalReps=130" },
        { "Force", "Type=strength;ForceCapMin=15;Lifts[0]={Back squat};Lifts[1]={Bench press};Sets[0].Lift=0;Sets[0].Reps=5;Sets[0].Load=90;Sets[0].Percent=75;Sets[1].Lift=0;Sets[1].Reps=5;Sets[1].Load=90;Sets[1].Percent=75;Sets[2].Lift=0;Sets[2].Reps=3;Sets[2].Load=102,5;Sets[2].Failed=true;Sets[3].Lift=1;Sets[3].Reps=8;Sets[3].Load=60;Sets[3].Reserve=2" },
        { "Renfo of rounds, with a loaded hold", "Type=accessory;Times=4;Movements[0]={DB Row};Movements[1]={Plank};Reps[0]=12;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=22,5;Qty[0].Pair=true;Qty[1].Line=1;Qty[1].Unit=kg;Qty[1].Value=10;Qty[1].ExtraUnit=s;Qty[1].ExtraValue=45" },
        { "Renfo of two blocks", "Type=accessory;BlockRounds[0]=3;BlockRounds[1]=2;BlockOf[0]=0;BlockOf[1]=1;Movements[0]={Pull-up};Movements[1]={Plank};Reps[0]=8;Qty[0].Line=0;Qty[1].Line=1;Qty[1].Unit=s;Qty[1].Value=45" },
        { "Rest", "Type=rest;Rest=2:30" },
        { "Text", "Type=free_form;Description=Mobilité hanches\nCourse" },
        { "Sets that differ", "Type=accessory;Movements[0]={Bench press};Movements[1]={DB Row};Movements[2]={Rest};Reps[0]=10;Reps[1]=12;Reps[2]=1:30;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=50;Qty[1].Line=1;Qty[1].Unit=kg;Qty[1].Value=17,5;Qty[1].Pair=true;MoreSets[0].Line=0;MoreSets[0].Reps=8;MoreSets[0].Unit=kg;MoreSets[0].Value=62,5;MoreSets[1].Line=0;MoreSets[1].Reps=6;MoreSets[1].Unit=kg;MoreSets[2].Line=1;MoreSets[2].Reps=12;MoreSets[2].Unit=kg;MoreSets[2].Value=17,5;MoreSets[2].Pair=true" },
        { "Rests that differ", "Type=accessory;Movements[0]={Pull-up};Movements[1]={Rest};Reps[0]=10;Reps[1]=1:00;Qty[0].Line=0;Qty[1].Line=1;MoreSets[0].Line=0;MoreSets[0].Reps=8;MoreSets[1].Line=1;MoreSets[1].Reps=1:30" },
        { "Loaded holds that differ", "Type=accessory;Movements[0]={Plank};Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=10;Qty[0].ExtraUnit=s;Qty[0].ExtraValue=45;MoreSets[0].Line=0;MoreSets[0].Unit=kg;MoreSets[0].Value=15;MoreSets[0].ExtraUnit=s;MoreSets[0].ExtraValue=30" },
        { "AMRAP by sets", "Type=amrap;DurationMin=12;Movements[0]={Burpee};Movements[1]={Ski erg};Reps[0]=10;Qty[0].Line=0;Qty[1].Line=1;Qty[1].Unit=cal;Qty[1].Value=10;MoreSets[0].Line=0;MoreSets[0].Reps=10;MoreSets[1].Line=0;MoreSets[1].Reps=8;MoreSets[2].Line=1;MoreSets[2].Unit=cal;MoreSets[2].Value=10;MoreSets[3].Line=1;MoreSets[3].Unit=cal;MoreSets[3].Value=10;Rounds=3;LastRoundState=partial;LastRound[0]=5;LastRound[1]=0" },
        { "Minutes, calories per hour and a half calorie", "Type=for_time;Movements[0]={Run};Movements[1]={Row erg};Movements[2]={Echo bike};Qty[0].Line=0;Qty[0].Unit=min;Qty[0].Value=5;Qty[1].Line=1;Qty[1].Unit=cal/h;Qty[1].Value=900;Qty[2].Line=2;Qty[2].Unit=cal;Qty[2].Value=14,5;Outcome=finished;TimeMin=8;TimeSec=42" },
        { "Sets with a warm-up", "Type=accessory;Movements[0]={Bench press};Reps[0]=10;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=50;Qty[0].Warmup=true;MoreSets[0].Line=0;MoreSets[0].Reps=8;MoreSets[0].Unit=kg;MoreSets[0].Value=60" },
        { "A rest among the movements", "Type=accessory;Movements[0]={Pull-up};Movements[1]={Rest};Reps[0]=10;Reps[1]=1:30;Qty[0].Line=0" },
        { "Half a metre", "Type=for_time;Movements[0]={Run};Qty[0].Line=0;Qty[0].Unit=m;Qty[0].Value=0,5;Outcome=finished;TimeMin=1;TimeSec=0" },
        { "Words beside the movements", "Type=amrap;DurationMin=12;Description=En partner;Movements[0]={Burpee};Reps[0]=10;Qty[0].Line=0;Rounds=5;ExtraReps=3" },
        { "A warm-up and a note", "Type=strength;ForceCapMin=12;Warmup=true;Note=Ceinture;Lifts[0]={Back squat};Sets[0].Lift=0;Sets[0].Reps=5;Sets[0].Load=60;Sets[0].Warmup=true;Sets[1].Lift=0;Sets[1].Reps=5;Sets[1].Load=80" },
        { "The search for a first max", "Type=strength;ForceCapMin=20;FirstPrSearch=true;Lifts[0]={Back squat};Sets[0].Lift=0;Sets[0].Reps=1;Sets[0].Load=80;Sets[0].Reserve=2" },
        { "EMOM every 90 s", "Type=emom;IntervalCount=8;IntervalSeconds=90;Movements[0]={Burpee};Reps[0]=10;Qty[0].Line=0;TotalReps=80" },
        { "Reps at the cap", "Type=for_time;CapMin=10;Movements[0]={Burpee};Reps[0]=100;Qty[0].Line=0;Outcome=capped;RepsAtCap=80" },
        { "A warm-up set without a load", "Type=accessory;Warmup=true;Movements[0]={Pull-up};Reps[0]=5;Qty[0].Line=0;Qty[0].Warmup=true;MoreSets[0].Line=0;MoreSets[0].Reps=8" },
        { "EMOM of sets in each interval, done twice", "Type=emom;Times=2;IntervalCount=5;IntervalSeconds=120;Movements[0]={Echo bike};Movements[1]={Pull-up};Reps[0]=;Reps[1]=7;Qty[0].Line=0;Qty[0].Unit=cal;Qty[0].Value=15;Qty[1].Line=1;MoreSets[0].Line=0;MoreSets[0].Unit=cal;MoreSets[0].Value=15;MoreSets[1].Line=1;MoreSets[1].Reps=5;TotalReps=94" },
        { "EMOM in turn with reps and a rest", "Type=emom;IntervalCount=9;IntervalSeconds=60;Movements[0]={Burpee};Movements[1]={Row erg};Movements[2]={Rest};Reps[0]=12;Reps[1]=;Reps[2]=1:00;Intervals[0].Line=0;Intervals[0].Value=1:00;Intervals[1].Line=1;Intervals[1].Value=1:00;Qty[0].Line=0;Qty[1].Line=1;Qty[1].Unit=cal;Qty[1].Value=15;TotalReps=81" },
        { "AMRAP in words", "Type=amrap;DurationMin=12;Description=10 burpees\nEn partner;Rounds=5;LastRoundState=total;ExtraReps=3" },
        { "Renfo in words", "Type=accessory;Times=3;Description=Gainage au choix" },
        { "Read from a photo", "Type=amrap;DurationMin=12;SourceText=AMRAP 12;SourceType=amrap;Movements[0]={Burpee};Reps[0]=10;Qty[0].Line=0;Rounds=5;ExtraReps=3" },
        { "Words read from a photo", "Type=free_form;Description=Mobilité;SourceText=MOBILITY;SourceType=free_form" },
        { "A benchmark of sets, done twice", "Type=for_time;Times=2;BenchmarkKey=fran;BenchmarkVersion=rx;CapMin=10;Movements[0]={Thruster};Movements[1]={Pull-up};Reps[0]=21;Reps[1]=21;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=40;Qty[1].Line=1;MoreSets[0].Line=0;MoreSets[0].Reps=15;MoreSets[0].Unit=kg;MoreSets[0].Value=40;MoreSets[1].Line=0;MoreSets[1].Reps=9;MoreSets[1].Unit=kg;MoreSets[1].Value=40;MoreSets[2].Line=1;MoreSets[2].Reps=15;MoreSets[3].Line=1;MoreSets[3].Reps=9;Outcome=finished;TimeMin=9;TimeSec=48" },
        { "A benchmark", "Type=for_time;BenchmarkKey=fran;BenchmarkVersion=rx;CapMin=10;Movements[0]={Thruster};Movements[1]={Pull-up};Reps[0]=45;Reps[1]=45;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=43;Qty[1].Line=1;Outcome=finished;TimeMin=4;TimeSec=48" },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task A_part_sent_back_as_it_was_read_keeps_everything(string kind, string fields)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, fields);
        var before = await Dump();

        var page = await (await browser.Get($"/sessions/{id}/edit")).ReadHtml();

        Assert.True(page.QuerySelector("#steps-form") is not null, $"{kind}\n{before}");
        Assert.Null(page.QuerySelector("#session-form"));
        var saved = await browser.Post($"/sessions/{id}/edit", TokenOf(page), [("Date", "2026-12-03T18:30"), ("Notes", "Au parc"), ("Rpe", "7"), ("Version", page.QuerySelector("input[name=Version]")!.GetAttribute("value")!), .. FieldsShown(page), .. Other]);

        Assert.Equal((kind, HttpStatusCode.Redirect), (kind, saved.StatusCode));
        Assert.Equal(before, await Dump());
    }

    // #796: « Refaire un autre jour » opens the same pages on a copy, saved here as the script sends it when nothing is touched.
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task A_part_done_again_keeps_what_it_is_made_of_without_its_result(string kind, string fields)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = Guid.Parse(await Log(browser, fields));
        var before = await Dump();
        var day = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(2);

        var page = await (await browser.Get($"/sessions/new/filled?from={id}")).ReadHtml();

        Assert.True(page.QuerySelector("#steps-form") is not null, kind);
        var copy = await browser.Post("/sessions/new/filled", TokenOf(page), [("Date", $"{day:yyyy-MM-dd}T18:30"), ("Steps", "{}"), .. FieldsShown(page), .. Other]);
        Assert.Equal((kind, HttpStatusCode.Redirect), (kind, copy.StatusCode));
        var again = await Dump(Guid.Parse(Html.SessionId(copy.Headers.Location!.OriginalString)));
        // No longer a benchmark, a For Time done twice is one of two rounds (#791).
        var expected = kind.EndsWith("done twice", StringComparison.Ordinal) && fields.StartsWith("Type=for_time", StringComparison.Ordinal) ? before.Replace("BlockRounds=", "BlockRounds=2", StringComparison.Ordinal).Replace("Times=2", "Times=1", StringComparison.Ordinal) : before;
        Assert.Equal(Made(expected), Made(again));
        Assert.Equal(before, await Dump(id));
        Assert.Contains("SourceKind=Manual", again, StringComparison.Ordinal);
        Assert.Matches("BenchmarkKey= ", again);
    }

    /// <summary>A dump without the result and without what the part was made from.</summary>
    private static string Made(string dump) => System.Text.RegularExpressions.Regex.Replace(dump, @"\b(Rounds|ExtraReps|LastRoundReps|Outcome|TimeSeconds|TotalReps|RepsAtCap|RepsMissing|BenchmarkKey|BenchmarkVersion|SourceKind|SourceText)=.*?(?= \w+=|$)", "", System.Text.RegularExpressions.RegexOptions.Multiline);

    // #769: what the script gets to show the sets one by one.
    [Fact]
    public async Task Sets_are_given_with_their_units_and_a_renfo_of_sets_says_it_is_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        async Task<JsonElement> Part(string fields) => JsonElement.Parse((await (await browser.Get($"/sessions/{await Log(browser, fields)}/edit")).ReadHtml()).QuerySelector("#steps-form")!.GetAttribute("data-session")!).GetProperty("parts")[0];
        static string Said(JsonElement line) => $"{line.GetProperty("series")} {line.GetProperty("cols")} {(line.GetProperty("rows").ValueKind == JsonValueKind.Null ? "" : string.Join(' ', line.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("v").GetRawText())))} {line.GetProperty("rests")}";

        var renfo = await Part("Type=accessory;Movements[0]={Bench press};Movements[1]={Rest};Movements[2]={Plank};Reps[0]=10;Reps[1]=1:15;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=50;Qty[1].Line=1;Qty[2].Line=2;Qty[2].Unit=s;Qty[2].Value=45;MoreSets[0].Line=0;MoreSets[0].Reps=10;MoreSets[0].Unit=kg;MoreSets[0].Value=50");
        var forTime = await Part("Type=for_time;Movements[0]={Burpee};Movements[1]={Rest};Reps[0]=10;Reps[1]=1:00;Qty[0].Line=0;Qty[1].Line=1;MoreSets[0].Line=0;MoreSets[0].Reps=10;Outcome=finished;TimeMin=8;TimeSec=42");

        Assert.True(renfo.GetProperty("bySets").GetBoolean());
        Assert.Equal(["""1 ["reps","kg"] ["10","50"] ["10","50"] """, """1   ["75","75"]""", """1 ["s","kg"] ["45",""] """], renfo.GetProperty("blocks")[0].GetProperty("lines").EnumerateArray().Select(Said));
        Assert.False(forTime.GetProperty("bySets").GetBoolean());
        Assert.Equal(["2   ", """1   ["60"]"""], forTime.GetProperty("blocks")[0].GetProperty("lines").EnumerateArray().Select(Said));
    }

    // #771
    [Fact]
    public async Task An_attempt_of_a_benchmark_is_named_and_gives_back_its_marks()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, "Type=for_time;BenchmarkKey=fran;BenchmarkVersion=rx;CapMin=10;Movements[0]={Thruster};Reps[0]=45;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=43;Outcome=finished;TimeMin=4;TimeSec=48");

        var part = JsonElement.Parse((await (await browser.Get($"/sessions/{id}/edit")).ReadHtml()).QuerySelector("#steps-form")!.GetAttribute("data-session")!).GetProperty("parts")[0];

        Assert.Equal("Fran · Rx", part.GetProperty("attempt").GetString());
        Assert.Equal("""[["BenchmarkKey","fran"],["BenchmarkVersion","rx"]]""", part.GetProperty("marks").GetRawText());
    }

    // #772: what no form saves any more, read as the session form does.
    [Fact]
    public async Task Seconds_and_second_quantities_of_old_sessions_open_in_the_steps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, "Type=amrap;DurationMin=12;Movements[0]={Wall ball};Reps[0]=15;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=9;Rounds=5;ExtraReps=3");
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            await db.Database.ExecuteSqlAsync($"update session_parts set duration_seconds = 750 where position = 0", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlAsync($"insert into part_movement_quantities (id, athlete_id, line_id, unit, value, pair) select gen_random_uuid(), athlete_id, line_id, 'm', 3, false from part_movement_quantities", TestContext.Current.CancellationToken);
        }

        var part = JsonElement.Parse((await (await browser.Get($"/sessions/{id}/edit")).ReadHtml()).QuerySelector("#steps-form")!.GetAttribute("data-session")!).GetProperty("parts")[0];

        Assert.Equal("12", part.GetProperty("duration").GetString());
        Assert.Single(Assert.Single(part.GetProperty("lines").EnumerateArray()).GetProperty("rows").EnumerateArray());
    }

    [Fact]
    public async Task The_long_form_opens_when_asked_and_without_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, "Type=free_form;Description=Course");

        var page = await (await browser.Get($"/sessions/{id}/edit")).ReadHtml();
        var full = await (await browser.Get($"/sessions/{id}/edit?form=full")).ReadHtml();

        Assert.Equal($"0;url=/sessions/{id}/edit?form=full", page.QuerySelector("noscript meta")!.GetAttribute("content"));
        Assert.Equal($"/sessions/{id}/edit?form=full", page.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.True(page.QuerySelector("[data-band]")!.HasAttribute("hidden"));
        Assert.All(page.QuerySelectorAll("#steps-form > section"), s => Assert.True(s.HasAttribute("hidden")));
        Assert.Equal($"/sessions/{id}/edit", full.QuerySelector("#session-form")!.GetAttribute("action"));
    }

    [Fact]
    public async Task A_refused_correction_and_a_conflict_come_back_in_the_steps_with_what_was_held()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, "Type=free_form;Description=Course");
        var token = TokenOf(await (await browser.Get($"/sessions/{id}/edit")).ReadHtml());
        Task<HttpResponseMessage> Post(string text) => browser.Post($"/sessions/{id}/edit", token, ("Date", "2026-12-03T18:30"), ("Version", "1"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", text), ("Steps", "{\"parts\":[]}"));

        var refused = await (await Post(" ")).ReadHtml();
        var conflict = await (await Post("Vélo")).ReadHtml();

        Assert.Equal("p1-desc", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
        Assert.All([refused, conflict], page => Assert.Equal("{\"parts\":[]}", page.QuerySelector("#steps-form")!.GetAttribute("data-steps")));
        Assert.Contains("Modifié entre-temps", conflict.QuerySelector("[data-step=edit] .alert-warn")!.TextContent, StringComparison.Ordinal);
        Assert.NotEqual("1", conflict.QuerySelector("input[name=Version]")!.GetAttribute("value"));
    }

    /// <summary>The token of the form itself: with an address of its own, a form has one only when asked.</summary>
    private static string TokenOf(AngleSharp.Html.Dom.IHtmlDocument page) =>
        page.QuerySelector("#steps-form input[name=__RequestVerificationToken], #session-form input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
    // #768
    [Fact]
    public async Task A_plan_is_corrected_without_a_score_then_validated_with_its_score_and_its_effort()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var day = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(2);
        (string, string)[] plan = [("Parts[0].Type", "emom"), ("Parts[0].IntervalCount", "10"), ("Parts[0].IntervalSeconds", "60"), ("Parts[0].Movements[0]", await Id("Burpee")), ("Parts[0].Intervals[0].Line", "0"), ("Parts[0].Intervals[0].Value", "1:00"), ("Parts[0].Qty[0].Line", "0")];
        var saved = await browser.Post("/sessions/new", token, [("Date", $"{day:yyyy-MM-dd}T07:00"), .. plan]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var path = saved.Headers.Location!.OriginalString;

        var ahead = await (await browser.Get(path + "/edit")).ReadHtml();

        Assert.Equal("plan", ahead.QuerySelector("#steps-form")!.GetAttribute("data-edit"));
        Assert.Empty(ahead.QuerySelectorAll("input[name=Rpe]"));
        Assert.NotNull(ahead.QuerySelector("[data-step=edit] button[type=submit]"));
        Assert.Equal($"{path}/edit", (await (await browser.Get(path)).ReadHtml()).QuerySelector("main .session-head a.btn")!.GetAttribute("href"));

        // Saved as it was read, it stays a plan.
        var moved = await browser.Post(path + "/edit", TokenOf(ahead), [("Date", $"{day:yyyy-MM-dd}T08:00"), ("Version", ahead.QuerySelector("input[name=Version]")!.GetAttribute("value")!), ("Steps", "{\"parts\":[]}"), .. FieldsShown(ahead)]);
        Assert.Equal(HttpStatusCode.Redirect, moved.StatusCode);
        Assert.Equal("Planifiée", (await (await browser.Get(path)).ReadHtml()).QuerySelector("main .stack-sm .tag")!.TextContent);

        _app.Time.Advance(TimeSpan.FromDays(3));
        browser = await _app.SignedInBrowser(StubUser.Member());
        var due = await (await browser.Get(path + "/edit")).ReadHtml();
        var page = await (await browser.Get(path)).ReadHtml();

        Assert.Equal("validate", due.QuerySelector("#steps-form")!.GetAttribute("data-edit"));
        Assert.Null(due.QuerySelector("[data-step=edit] button[type=submit]"));
        Assert.Null(due.QuerySelector("[data-step=end] input[name=Rpe]"));
        Assert.Equal(["Enregistrer sans RPE", "Enregistrer"], due.QuerySelectorAll("[data-step=rpe] button[type=submit]").Select(b => b.TextContent.Trim()));
        // « Valider » opens the score, « Modifier » the parts of the same page.
        Assert.Equal($"{path}/edit", page.QuerySelector("main .btn-row a")!.GetAttribute("href"));
        Assert.Equal($"{path}/edit#parties", page.QuerySelector("main .session-head a.btn")!.GetAttribute("href"));

        var version = due.QuerySelector("input[name=Version]")!.GetAttribute("value")!;
        token = TokenOf(due);
        var refused = await (await browser.Post(path + "/edit", token, [("Date", $"{day:yyyy-MM-dd}T07:00"), ("Version", version), ("Steps", "{\"parts\":[]}"), .. plan])).ReadHtml();
        Assert.Equal("p1-totalreps", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
        var done = await browser.Post(path + "/edit", token, [("Date", $"{day:yyyy-MM-dd}T07:00"), ("Version", version), ("Rpe", "8"), ("Steps", "{\"parts\":[]}"), .. plan, ("Parts[0].TotalReps", "96")]);
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        var after = await (await browser.Get(path)).ReadHtml();
        Assert.Null(after.QuerySelector("main .stack-sm .tag"));
        Assert.Contains("96 reps", after.QuerySelector("main .score-band")!.TextContent, StringComparison.Ordinal);
        Assert.NotNull(after.QuerySelector("main .score-band .rpe-8"));
    }

    /// <summary>The fields of the first part, as the page has them for the script.</summary>
    private static (string, string)[] FieldsShown(AngleSharp.Html.Dom.IHtmlDocument page) =>
        [.. JsonElement.Parse(page.QuerySelector("#steps-form")!.GetAttribute("data-session")!).GetProperty("parts")[0].GetProperty("fields").EnumerateArray().Select(f => ($"Parts[0].{f[0].GetString()}", f[1].GetString()!))];

    private async Task<string> Id(string movement)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.SingleAsync(m => m.Name == movement, TestContext.Current.CancellationToken)).Id.ToString();
    }

    private async Task<string> Log(HttpClient browser, string fields)
    {
        Dictionary<string, Guid> ids;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            ids = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.ToDictionaryAsync(m => m.Name, m => m.Id, TestContext.Current.CancellationToken);
        }

        var part = fields.Split(';').Select(f => f.Split('=', 2)).Select(f => ($"Parts[0].{f[0]}", f[1].StartsWith('{') ? ids[f[1][1..^1]].ToString() : f[1]));
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [("Date", "2026-12-03T18:30"), ("Notes", "Au parc"), ("Rpe", "7"), .. part, .. Other]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Html.SessionId(response.Headers.Location!.OriginalString);
    }

    /// <summary>Every column of the first part and of all it holds, but the ids, which a save renews.</summary>
    private async Task<string> Dump(Guid? session = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var part = await db.Set<SessionPart>().IgnoreQueryFilters()
            .Include(p => p.Movements).ThenInclude(m => m.Quantities).Include(p => ((StrengthPart)p).Sets)
            .SingleAsync(p => p.Position == 0 && (session == null || p.SessionId == session), TestContext.Current.CancellationToken);
        string Columns(object row) => string.Join(' ', db.Entry(row).Properties.Where(p => !p.Metadata.Name.EndsWith("Id", StringComparison.Ordinal) || p.Metadata.Name == "MovementId")
            .OrderBy(p => p.Metadata.Name, StringComparer.Ordinal).Select(p => $"{p.Metadata.Name}={(p.CurrentValue is Array a ? string.Join('-', a.Cast<object>()) : Convert.ToString(p.CurrentValue, CultureInfo.InvariantCulture))}"));
        IEnumerable<object> rows = [part, .. part.Movements.OrderBy(m => m.Position).ThenBy(m => m.SetPosition).SelectMany(m => new object[] { m }.Concat(m.OrderedQuantities())), .. (part as StrengthPart)?.Sets.OrderBy(s => s.Position).AsEnumerable<object>() ?? []];
        return string.Join('\n', rows.Select(Columns));
    }
}
