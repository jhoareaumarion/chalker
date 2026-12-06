using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #40: correct or delete a rep-max record.
public class CorrectRecordTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_edit_form_is_reached_from_the_history_and_filled_with_the_record()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 3, "97,5", "2026-03-07", "Enfin");

        var history = await Page(browser, $"/lifts/{squat}?reps=3");
        var link = history.QuerySelector("li.record a.text-link")!;
        Assert.Equal("Modifier le record du 7 mars 2026, 97,5 kg", link.GetAttribute("aria-label"));

        var form = await Page(browser, link.GetAttribute("href")!);
        Assert.Equal("Back squat", form.QuerySelector("form strong")!.TextContent);
        Assert.Equal("3", form.QuerySelector("input[name=Reps][checked]")!.GetAttribute("value"));
        Assert.Equal("97,5", form.QuerySelector("input#load")!.GetAttribute("value"));
        Assert.Equal("2026-03-07", form.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal("Enfin", form.QuerySelector("textarea#note")!.TextContent);
    }

    [Fact]
    public async Task Editing_load_date_reps_and_note_recalculates_the_history_and_the_board()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        var wrong = RecordId(await Record(browser, squat, 1, "150", "2026-04-01"));

        var edited = await Edit(browser, wrong, ("Reps", "1"), ("Load", "105"), ("Date", "2026-05-01"), ("Note", "Corrigé"));

        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        Assert.Equal($"/lifts/{squat}?reps=1", edited.Headers.Location!.OriginalString);
        var history = await Page(browser, $"/lifts/{squat}?reps=1");
        Assert.Equal(["105 kg", "100 kg"], history.QuerySelectorAll(".record-load").Select(l => l.ChildNodes[0].TextContent.Trim()));
        Assert.Equal("+5 kg", history.QuerySelector("li.record.is-current .gain")!.TextContent);
        Assert.Equal("Corrigé", history.QuerySelector("li.record.is-current .record-note")!.TextContent);
        Assert.Contains("105", (await Page(browser, "/prs")).QuerySelector(".pr-cell")!.TextContent, StringComparison.Ordinal);

        // Moving it to another rep count takes it out of the 1RM history.
        await Edit(browser, wrong, ("Reps", "5"), ("Load", "105"), ("Date", "2026-05-01"), ("Note", ""));
        Assert.Single((await Page(browser, $"/lifts/{squat}?reps=1")).QuerySelectorAll("li.record"));
        Assert.Single((await Page(browser, $"/lifts/{squat}?reps=5")).QuerySelectorAll("li.record"));
    }

    [Fact]
    public async Task An_edit_follows_the_creation_rules_and_changes_nothing_when_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var id = RecordId(await Record(browser, squat, 1, "100", "2026-03-01"));
        var tomorrow = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var refused = await Edit(browser, id, ("Reps", "2"), ("Load", "0"), ("Date", tomorrow), ("Note", new string('a', 301)));

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var page = await refused.ReadHtml();
        Assert.Equal(["#reps-1", "#load", "#date", "#note"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("0", page.QuerySelector("input#load")!.GetAttribute("value"));
        Assert.Equal("100 kg", (await Page(browser, $"/lifts/{squat}")).QuerySelector(".record-load")!.ChildNodes[0].TextContent.Trim());
    }

    [Fact]
    public async Task Deleting_asks_for_confirmation_then_recalculates()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        var id = RecordId(await Record(browser, squat, 1, "110", "2026-04-01", "Jour sans"));

        var confirm = await Page(browser, $"/prs/{id}/delete");
        Assert.Equal("Supprimer ce record ?", confirm.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Back squat", "1RM · 110 kg", "1 avril 2026", "Jour sans"], confirm.QuerySelectorAll(".dl dd").Select(d => d.TextContent));
        Assert.Equal($"/prs/{id}/edit", confirm.QuerySelector(".actionbar a")!.GetAttribute("href"));
        Assert.Equal(2, (await Page(browser, $"/lifts/{squat}")).QuerySelectorAll("li.record").Length);

        var token = await browser.AntiforgeryToken($"/prs/{id}/delete");
        var deleted = await browser.Post($"/prs/{id}/delete", token);

        Assert.Equal($"/lifts/{squat}?reps=1", deleted.Headers.Location!.OriginalString);
        var history = await Page(browser, $"/lifts/{squat}");
        Assert.Equal(["100 kg"], history.QuerySelectorAll(".record-load").Select(l => l.ChildNodes[0].TextContent.Trim()));
        Assert.NotNull(history.QuerySelector("li.record.is-current"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/prs/{id}/edit")).StatusCode);
    }

    [Fact]
    public async Task Another_athlete_cannot_edit_or_delete_my_record() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var squat = await LiftId("back squat");
            var id = RecordId(await Record(athleteA, squat, 3, "100", "2026-03-01", "À moi"));
            return new IsolationCase(
                [(HttpMethod.Get, $"/prs/{id}/edit"), (HttpMethod.Post, $"/prs/{id}/edit"), (HttpMethod.Get, $"/prs/{id}/delete"), (HttpMethod.Post, $"/prs/{id}/delete")],
                async owner =>
                {
                    var form = await Page(owner, $"/prs/{id}/edit");
                    Assert.Equal("100", form.QuerySelector("input#load")!.GetAttribute("value"));
                    Assert.Equal("À moi", form.QuerySelector("textarea#note")!.TextContent);
                });
        });

    private static async Task<HttpResponseMessage> Edit(HttpClient browser, Guid id, params (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken($"/prs/{id}/edit");
        return await browser.Post($"/prs/{id}/edit", token, fields);
    }

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task<HttpResponseMessage> Record(HttpClient browser, Guid lift, int reps, string load, string date, string note = "")
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        var response = await browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", reps.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", note));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private static Guid RecordId(HttpResponseMessage saved) =>
        Guid.Parse(saved.Headers.Location!.OriginalString.Split("saved=")[1]);

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
