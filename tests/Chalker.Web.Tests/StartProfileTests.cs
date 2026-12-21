using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #836, ADR 0057: « Ton profil » also asks the height and the weight, both optional. The sex is in SexTests.
public class StartProfileTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Both_are_optional_rows_and_left_empty_they_save_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Step(browser);

        Assert.Equal(["Taille (facultatif)Ajouter", "Poids (facultatif)Ajouter"], Rows(page));
        Assert.Empty(page.QuerySelectorAll("details[open]"));
        Assert.Contains("Aucun autre athlète ne voit ta taille ni ton poids.", page.QuerySelector("main form")!.TextContent, StringComparison.Ordinal);

        Assert.Equal("/start/skills", (await Continue(browser, "men", "", "")).Headers.Location!.OriginalString);

        await AssertNothingStored();
    }

    [Fact]
    public async Task What_is_given_is_in_Profil_with_todays_date_and_shown_when_coming_back()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        await Continue(browser, "women", "178", "74,5");

        var (height, weights) = await Stored();
        Assert.Equal((short)178, height);
        Assert.Equal((74.5m, Today), Assert.Single(weights));
        Assert.Equal(["Taille (facultatif)178 cm", "Poids (facultatif)74,5 kg"], Rows(await Step(browser)));
        var profile = await (await browser.Get("/profile")).ReadHtml();
        var section = profile.QuerySelector("section[aria-labelledby=h-body]")!.TextContent;
        Assert.Contains("178 cm", section, StringComparison.Ordinal);
        Assert.Contains("74,5 kg", section, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Continuing_again_adds_nothing_even_another_day_and_another_value_the_same_day_replaces()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var first = Today;
        await Continue(browser, "men", "178", "74,5");
        await Continue(browser, "men", "178", "74,5");
        Assert.Single((await Stored()).Weights);

        await Continue(browser, "men", "179", "75");
        var (height, weights) = await Stored();
        Assert.Equal((short)179, height);
        Assert.Equal([(75m, first)], weights);

        _app.Time.Advance(TimeSpan.FromDays(1));
        browser = await _app.SignedInBrowser(StubUser.Member());
        await Continue(browser, "men", "179", "75,0");
        Assert.Equal([(75m, first)], (await Stored()).Weights);
        await Continue(browser, "men", "179", "76");
        Assert.Equal([(75m, first), (76m, first.AddDays(1))], (await Stored()).Weights);
    }

    [Fact]
    public async Task Taking_them_back_removes_the_height_and_the_weight_of_today_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var first = Today;
        await Continue(browser, "men", "178", "74,5");
        _app.Time.Advance(TimeSpan.FromDays(1));
        browser = await _app.SignedInBrowser(StubUser.Member());
        await Continue(browser, "men", "178", "75");

        await Continue(browser, "men", "", "");

        var (height, weights) = await Stored();
        Assert.Null(height);
        Assert.Equal([(74.5m, first)], weights);
    }

    [Theory]
    [InlineData("", "178", "74,5", "sex-err")]
    [InlineData("men", "99", "74,5", "height-err")]
    [InlineData("men", "178", "301", "weight-err")]
    [InlineData("men", "grand", "lourd", "height-err,weight-err")]
    public async Task A_refused_value_keeps_everything_given_and_saves_nothing(string sex, string height, string weight, string errors)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Continue(browser, sex, height, weight);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(errors, string.Join(',', page.QuerySelectorAll("main .error-msg").Select(e => e.Id)));
        Assert.Equal((sex, height, weight), (page.QuerySelector("input[name=Sex]:checked")?.GetAttribute("value") ?? "", page.QuerySelector("#height")!.GetAttribute("value"), page.QuerySelector("#weight")!.GetAttribute("value")));
        // The row of a refused value is open, so that its message is read.
        Assert.All(page.QuerySelectorAll("details"), row => Assert.Equal(row.QuerySelector(".error-msg") is not null, row.HasAttribute("open")));
        await AssertNothingStored();
    }

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);

    private static async Task<IHtmlDocument> Step(HttpClient browser) => await (await browser.Get("/start/profile")).ReadHtml();

    private static async Task<HttpResponseMessage> Continue(HttpClient browser, string sex, string height, string weight) =>
        await browser.Post("/start/profile", await browser.AntiforgeryToken("/start/profile"), ("Sex", sex), ("Height", height), ("Weight", weight));

    private static IEnumerable<string> Rows(IHtmlDocument page) => page.QuerySelectorAll("main details summary").Select(s => s.TextContent.Trim());

    private async Task AssertNothingStored()
    {
        var (height, weights) = await Stored();
        Assert.Null(height);
        Assert.Empty(weights);
    }

    private async Task<(short? Height, List<(decimal, DateOnly)> Weights)> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var cancel = TestContext.Current.CancellationToken;
        var weights = await db.BodyWeights.IgnoreQueryFilters().AsNoTracking().OrderBy(w => w.MeasuredOn).ToListAsync(cancel);
        return (await db.Athletes.Select(a => a.HeightCm).SingleAsync(cancel), [.. weights.Select(w => (w.WeightKg!.Value, w.MeasuredOn))]);
    }
}
