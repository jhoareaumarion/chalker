using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #34: correct or delete a session I logged.
public class EditSessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Edit_shows_every_field_of_the_session_and_its_parts_as_saved()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);

        var page = await (await browser.Get($"{detail}/edit")).ReadHtml();

        Assert.Equal("Modifier la séance", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("2026-12-03", page.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal("WOD du jeudi", page.QuerySelector("input#title")!.GetAttribute("value"));
        Assert.Equal("Bonne séance", page.QuerySelector("textarea#notes")!.TextContent);
        Assert.Equal(["strength", "emom", "for_time", "amrap", "free_form"], page.QuerySelectorAll("select[id$='-type'] option[selected]").Select(o => o.GetAttribute("value")));
        Assert.Equal("Back squat", page.QuerySelector("select#p1-lift option[selected]")!.TextContent);
        Assert.Equal([("5", "80"), ("3", "92,5")], page.QuerySelectorAll("#partie-1 tbody tr").Select(r => (r.QuerySelector("input[id$='-reps']")!.GetAttribute("value"), r.QuerySelector("input[id$='-load']")!.GetAttribute("value"))));
        Assert.Equal("Tempo", page.QuerySelector("textarea#p1-note")!.TextContent);
        Assert.Equal(("60", "10", "6", "62,5"), (Value(page, "p2-len"), Value(page, "p2-count"), Value(page, "p2-done"), Value(page, "p2-load")));
        Assert.NotNull(page.QuerySelector("input#p2-res-failed[checked]"));
        Assert.Equal(("15", "00", "143"), (Value(page, "p3-cap-min"), Value(page, "p3-cap-sec"), Value(page, "p3-capreps")));
        Assert.NotNull(page.QuerySelector("input#p3-out-capped[checked]"));
        Assert.Equal(("12", "30", "5", "12"), (Value(page, "p4-dur-min"), Value(page, "p4-dur-sec"), Value(page, "p4-rounds"), Value(page, "p4-reps")));
        Assert.Equal("Cool-down\nstretching", page.QuerySelector("textarea#p5-desc")!.TextContent);
        Assert.Equal("Enregistrer les modifications", page.QuerySelector(".actionbar button")!.TextContent.Trim());
    }

    [Fact]
    public async Task Saving_the_unchanged_form_keeps_the_session_as_it_was()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);
        var before = Summary(await (await browser.Get(detail)).ReadHtml());

        var response = await SubmitAsShown(browser, $"{detail}/edit");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(before, Summary(await (await browser.Get(detail)).ReadHtml()));
    }

    [Fact]
    public async Task An_edit_replaces_the_fields_and_parts_and_shows_when_it_was_last_modified()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);
        _app.Time.Advance(TimeSpan.FromHours(3));

        var response = await Post(browser, $"{detail}/edit", [("Date", "2026-12-02"), ("Title", "Corrigée"), ("Notes", ""), ("Parts[0].Type", "amrap"), ("Parts[0].Description", "Cindy"), ("Parts[0].DurationMin", "20"), ("Parts[0].Rounds", "18"), ("Parts[0].ExtraReps", "3")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(detail, response.Headers.Location!.OriginalString);
        var page = await (await browser.Get(detail)).ReadHtml();
        Assert.Equal("Corrigée", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("mercredi 2 décembre 2026", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal(["AMRAP"], page.QuerySelectorAll("main .part-view h2 .tag-type").Select(t => t.TextContent));
        Assert.Equal("18+3", page.QuerySelector("main .part-view .score")!.TextContent);
        var local = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris);
        var french = CultureInfo.GetCultureInfo("fr-FR");
        Assert.Equal($"Dernière modification le {local.ToString("d MMM yyyy", french)} à {local.ToString("HH:mm", french)}.", page.QuerySelector("main p.small")!.TextContent);
        Assert.Equal(0, await Count("strength_sets"));
    }

    [Fact]
    public async Task An_invalid_edit_is_refused_under_the_creation_rules_and_changes_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);

        var response = await Post(browser, $"{detail}/edit", [("Date", "2099-01-01"), ("Title", "X"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#date", "#p1-desc"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("WOD du jeudi", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main h1")!.TextContent);
    }

    [Fact]
    public async Task Structural_buttons_work_on_the_edit_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);

        var page = await (await Post(browser, $"{detail}/edit", [("Title", "T"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "A"), ("Action", "add-emom")])).ReadHtml();

        Assert.Equal(["Libre", "EMOM"], page.QuerySelectorAll("section.part .part-bar .tag-type").Select(t => t.TextContent));
        Assert.Equal("Modifier la séance", page.QuerySelector("main h1")!.TextContent);
    }

    [Fact]
    public async Task Delete_asks_for_confirmation_then_removes_the_session_its_parts_and_sets()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);

        var confirm = await (await browser.Get($"{detail}/delete")).ReadHtml();
        Assert.Equal("Supprimer cette séance ?", confirm.QuerySelector("main h1")!.TextContent);
        Assert.Equal("5 parties : Force, EMOM, For Time, AMRAP, Libre", confirm.QuerySelector("main .card p.muted")!.TextContent);
        Assert.Equal(detail, confirm.QuerySelector(".actionbar a")!.GetAttribute("href"));
        Assert.Equal(1, await Count("sessions"));

        var response = await Post(browser, $"{detail}/delete", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/sessions", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get(detail)).StatusCode);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .card-link"));
        Assert.Equal((0, 0, 0), (await Count("sessions"), await Count("session_parts"), await Count("strength_sets")));
    }

    [Fact]
    public async Task The_detail_offers_edit_and_delete()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await LogFullSession(browser);

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Equal([$"{detail}/edit", $"{detail}/delete"], page.QuerySelectorAll("main .btn-row a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public Task Another_athlete_cannot_edit_or_delete_my_session() =>
        _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var detail = await LogFullSession(athleteA);
            return new IsolationCase(
                [(HttpMethod.Get, $"{detail}/edit"), (HttpMethod.Post, $"{detail}/edit"), (HttpMethod.Get, $"{detail}/delete"), (HttpMethod.Post, $"{detail}/delete")],
                async owner =>
                {
                    var page = await (await owner.Get(detail)).ReadHtml();
                    Assert.Equal("WOD du jeudi", page.QuerySelector("main h1")!.TextContent);
                    Assert.Equal(5, page.QuerySelectorAll("main .part-view").Length);
                });
        });

    private static string? Value(IHtmlDocument page, string id) => page.QuerySelector($"#{id}")!.GetAttribute("value");

    private static string Summary(IHtmlDocument page) =>
        string.Join("|", page.QuerySelectorAll("main h1, main .eyebrow, main .prewrap, main .part-view").Select(e => e.TextContent));

    private async Task<string> LogFullSession(HttpClient browser)
    {
        var squat = await LiftId("back squat");
        var response = await Post(browser, "/sessions/new", [
            ("Date", "2026-12-03"), ("Title", "WOD du jeudi"), ("Notes", "Bonne séance"),
            ("Parts[0].Type", "strength"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"), ("Parts[0].Sets[1].Reps", "3"), ("Parts[0].Sets[1].Load", "92.5"), ("Parts[0].Note", "Tempo"),
            ("Parts[1].Type", "emom"), ("Parts[1].IntervalSeconds", "60"), ("Parts[1].IntervalCount", "10"), ("Parts[1].Description", "3 power cleans"), ("Parts[1].Result", "failed"), ("Parts[1].IntervalsCompleted", "6"), ("Parts[1].Load", "62,5"),
            ("Parts[2].Type", "for_time"), ("Parts[2].CapMin", "15"), ("Parts[2].CapSec", "00"), ("Parts[2].Description", "Chipper"), ("Parts[2].Outcome", "capped"), ("Parts[2].RepsAtCap", "143"),
            ("Parts[3].Type", "amrap"), ("Parts[3].DurationMin", "12"), ("Parts[3].DurationSec", "30"), ("Parts[3].Description", "10 pull-ups"), ("Parts[3].Rounds", "5"), ("Parts[3].ExtraReps", "12"),
            ("Parts[4].Type", "free_form"), ("Parts[4].Description", "Cool-down\r\nstretching")]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    /// <summary>Posts the edit form back with every value it shows, as a browser would.</summary>
    private static async Task<HttpResponseMessage> SubmitAsShown(HttpClient browser, string path)
    {
        var page = await (await browser.Get(path)).ReadHtml();
        var fields = new List<(string, string)>();
        foreach (var element in page.QuerySelectorAll("form input[name], form textarea[name], form select[name]"))
        {
            var name = element.GetAttribute("name")!;
            switch (element)
            {
                case IHtmlInputElement { Type: "radio" } radio when !radio.IsChecked:
                case IHtmlInputElement { Type: "hidden" } when name == "__RequestVerificationToken":
                    break;
                case IHtmlInputElement input:
                    fields.Add((name, input.Value));
                    break;
                case IHtmlTextAreaElement area:
                    fields.Add((name, area.Value));
                    break;
                case IHtmlSelectElement select:
                    fields.Add((name, select.Value!));
                    break;
            }
        }

        return await Post(browser, path, [.. fields]);
    }

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken(path.EndsWith("/delete", StringComparison.Ordinal) ? path : "/sessions/new");
        return await browser.Post(path, token, fields);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> Count(string table)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var sql = table switch
        {
            "sessions" => "SELECT count(*)::int AS \"Value\" FROM sessions",
            "session_parts" => "SELECT count(*)::int AS \"Value\" FROM session_parts",
            _ => "SELECT count(*)::int AS \"Value\" FROM strength_sets",
        };
        return await db.Database.SqlQueryRaw<int>(sql).SingleAsync(TestContext.Current.CancellationToken);
    }
}
