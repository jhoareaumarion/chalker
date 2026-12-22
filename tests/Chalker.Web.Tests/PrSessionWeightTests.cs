using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #891, ADR 0059: in a PR session, the weight of a lift's PR against today's.
public class PrSessionWeightTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private DateOnly PrDay => Today.AddDays(-60);

    private DateOnly BestDay => Today.AddDays(-150);

    [Fact]
    public async Task The_card_says_both_weights_and_the_best_ratio_in_the_summary_the_long_form_and_the_answer_to_the_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "84,5", PrDay);
        await Weigh(browser, "79", BestDay);
        await Weigh(browser, "82,3", Today);
        await Record(browser, squat, "105", PrDay);
        await Record(browser, squat, "102,5", BestDay);
        var path = $"/sessions/plan/pr?lift={squat}:1";
        string[] expected =
        [
            $"PR de 105 kg le {PrDay.ToString("d MMM yyyy", French)}, à 84,5 kg. Tu pèses 82,3 kg aujourd'hui.",
            // 102.5 / 79 = 1.30; 1.30 × 82.3 = 106.99.
            $"À ton poids d'aujourd'hui, ton meilleur ratio (1,30 × ton poids, {BestDay.ToString("MMMM yyyy", French)}) vaut ≈ 107 kg.",
        ];

        var summary = await Page(browser, path);
        Assert.Equal(expected, Lines(((IHtmlTemplateElement)summary.QuerySelector("template[data-lift]")!).Content));

        var full = await Page(browser, path + "&form=full");
        Assert.Equal(expected, Lines(full.QuerySelector("[data-lift-card]")!));
        // It changes no target.
        Assert.Contains("Cible : 107,5 kg", Flat(full.QuerySelector("[data-lift-card]")!.TextContent), StringComparison.Ordinal);

        // The script's question, as a browser sends it.
        using var ask = new HttpRequestMessage(HttpMethod.Post, new Uri(path + "&handler=Lift", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", summary.QuerySelector("#steps-form input[name=__RequestVerificationToken]")!.GetAttribute("value")!),
                new("Parts[0].Type", "strength"), new("Parts[0].ForceCapMin", "20"), new("Parts[0].Lifts[0]", squat.ToString()),
                new("Parts[0].Sets[0].Lift", "0"), new("Parts[0].Sets[0].Reps", "1"), new("Parts[0].Sets[0].Load", "110"),
            ]),
        };
        ask.Headers.Add("Sec-Fetch-Mode", "cors");
        var answer = await browser.SendAsync(ask, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(expected, Lines((await answer.ReadHtml()).Body!));

        using var copy = new HttpRequestMessage(HttpMethod.Get, new Uri(path + "&form=full", UriKind.Relative));
        copy.Headers.Add("Chalker-Copy", "1");
        Assert.Empty(Lines((await (await browser.SendAsync(copy, TestContext.Current.CancellationToken)).ReadHtml()).Body!));
    }

    [Theory]
    [InlineData("78,4", true)]
    [InlineData("81,6", true)]
    [InlineData("78,5", false)]
    [InlineData("81,5", false)]
    public async Task The_line_shows_from_2_percent_of_change(string today, bool shown)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", PrDay);
        await Weigh(browser, today, Today);
        await Record(browser, squat, "140", PrDay);

        Assert.Equal(shown ? 2 : 0, (await Card(browser, squat)).Length);
    }

    [Fact]
    public async Task There_is_no_line_without_a_weight_at_both_dates()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, "140", PrDay);
        await Weigh(browser, "70", Today.AddDays(-7));
        await Weigh(browser, "80", PrDay);
        // Nothing in the 7 days ending today.
        Assert.Empty(await Card(browser, squat));

        await Weigh(browser, "70", Today);
        Assert.Equal(2, (await Card(browser, squat)).Length);

        // A heavier record on a day without a weigh-in is the PR: no line.
        await Record(browser, squat, "145", PrDay.AddDays(20));
        Assert.Empty(await Card(browser, squat));
    }

    [Fact]
    public async Task The_setting_hides_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", PrDay);
        await Weigh(browser, "70", Today);
        await Record(browser, squat, "140", PrDay);
        Assert.Equal(2, (await Card(browser, squat)).Length);

        await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "hide"));

        Assert.Empty(await Card(browser, squat));
    }

    [Fact]
    public async Task No_athlete_gets_the_weight_or_the_records_of_another()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var squat = await LiftId("back squat");
        await Weigh(a, "80", PrDay);
        await Weigh(a, "70", Today);
        await Record(a, squat, "140", PrDay);
        await Record(b, squat, "90", PrDay);

        Assert.Empty(await Card(b, squat));

        await Weigh(b, "60", PrDay);
        await Weigh(b, "66", Today);
        var lines = await Card(b, squat);
        Assert.StartsWith("PR de 90 kg", lines[0], StringComparison.Ordinal);
        Assert.Contains("à 60,0 kg. Tu pèses 66,0 kg", lines[0], StringComparison.Ordinal);
        // 90 / 60, not the other's 140 / 80.
        Assert.Contains("(1,50 × ton poids", lines[1], StringComparison.Ordinal);
    }

    private static string[] Lines(IParentNode card) => [.. card.QuerySelectorAll(".weight-context").Select(p => Flat(p.TextContent))];

    private static async Task<string[]> Card(HttpClient browser, Guid lift) => Lines((await Page(browser, $"/sessions/plan/pr?lift={lift}:1&form=full")).Body!);

    private static string Flat(string text) => string.Join(' ', text.Replace('\u00a0', ' ').Replace('\u202f', ' ').Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries));

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task Weigh(HttpClient browser, string weight, DateOnly date)
    {
        var saved = await browser.Post("/profile/weight/new", await browser.AntiforgeryToken("/profile/weight/new"), ("Weight", weight), ("Date", Iso(date)));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
    }

    private static async Task Record(HttpClient browser, Guid lift, string load, DateOnly date)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", "1"), ("Load", load), ("Date", Iso(date)), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
