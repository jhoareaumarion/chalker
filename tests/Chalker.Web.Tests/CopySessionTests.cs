using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #402: "Refaire un autre jour" starts a new session from the parts of one I did.
public class CopySessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task A_session_with_a_score_starts_a_new_one_now_with_the_parts_but_not_their_result()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03T10:30"), ("Notes", "Bonne séance"),
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Description", "10 pull-ups"), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "12"),
            ("Parts[1].Type", "free_form"), ("Parts[1].Description", "Cool-down"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var page = await (await browser.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();

        // A plan holds no AMRAP, For Time or EMOM: this one starts now.
        Assert.StartsWith($"{Today:yyyy-MM-dd}T", page.QuerySelector("input#date")!.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Equal(["amrap", "free_form"], page.PartTypes());
        Assert.Equal("12", page.QuerySelector("#p1-dur-min")!.GetAttribute("value"));
        Assert.Equal("10 pull-ups", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Equal(("0", "0"), (page.QuerySelector("#p1-rounds")!.GetAttribute("value"), page.QuerySelector("#p1-reps")!.GetAttribute("value")));
        Assert.Equal("Cool-down", page.QuerySelector("textarea#p2-desc")!.TextContent);
        // The notes of that day stay with it, and nothing is saved until I confirm.
        Assert.Equal("", page.QuerySelector("textarea#notes")!.TextContent);
        Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main li.session-fold"));
    }

    [Fact]
    public async Task A_session_without_a_score_starts_a_plan_for_the_next_day_at_the_same_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03T10:30"),
            ("Parts[0].Type", "accessory"), ("Parts[0].Description", "12 curls"), ("Parts[0].Load", "12,5"));
        var form = await (await browser.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();

        var date = form.QuerySelector("input#date")!.GetAttribute("value")!;
        Assert.Equal($"{Today.AddDays(1):yyyy-MM-dd}T10:30", date);
        Assert.Null(form.QuerySelector("#p1-load"));
        var plan = await browser.Post("/sessions/new", token, ("Date", date), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "12 curls"), ("Parts[0].Load", "12,5"));

        Assert.Equal(HttpStatusCode.Redirect, plan.StatusCode);
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Single(list.QuerySelectorAll("main li.session-fold.planned"));
    }

    // #796: the same copy in the short pages.
    [Theory]
    [InlineData("accessory", "Copie de ta séance du jeu. 3 déc. Rien n’est enregistré pour l’instant.")]
    [InlineData("amrap", "Copie de ta séance du jeu. 3 déc., sans son score ni son RPE. Rien n’est enregistré pour l’instant.")]
    public async Task The_short_pages_open_on_the_copy_at_the_date_of_today_s_rule(string type, string said)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), ("Date", "2026-12-03T10:30"), ("Notes", "Bonne séance"), ("Rpe", "7"),
            ("Parts[0].Type", type), ("Parts[0].Description", "12 curls"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"));
        var id = Html.SessionId(saved.Headers.Location!.OriginalString);

        var page = await (await browser.Get($"/sessions/new/filled?from={id}")).ReadHtml();

        var form = page.QuerySelector("#steps-form")!;
        Assert.Equal("new", form.GetAttribute("data-edit"));
        Assert.StartsWith(type == "amrap" ? $"{Today:yyyy-MM-dd}T" : $"{Today.AddDays(1):yyyy-MM-dd}T10:30", page.QuerySelector("input#date")!.GetAttribute("value"), StringComparison.Ordinal);
        var session = System.Text.Json.JsonElement.Parse(form.GetAttribute("data-session")!);
        Assert.Equal(("Refaire une séance", said), (session.GetProperty("title").GetString(), session.GetProperty("said").GetString()));
        Assert.DoesNotContain("Bonne", form.OuterHtml, StringComparison.Ordinal);
        Assert.Equal($"/sessions/{id}", page.QuerySelector("[data-step=edit] [data-back]")!.GetAttribute("href"));
        Assert.Equal($"0;url=/sessions/new?from={id}", page.QuerySelector("noscript meta")!.GetAttribute("content"));
        Assert.Null(page.QuerySelector("[data-band]"));
    }

    [Fact]
    public async Task Another_athletes_session_starts_an_empty_form()
    {
        var owner = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        var token = await owner.AntiforgeryToken("/sessions/new");
        var saved = await owner.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Private"));
        var other = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        var page = await (await other.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();

        Assert.Equal("/sessions/choose", (await other.Get($"/sessions/new/filled?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).Headers.Location!.OriginalString);
        Assert.DoesNotContain("Private", page.Body!.TextContent, StringComparison.Ordinal);
        Assert.Empty(page.PartTypes().OfType<string>());
    }
}
