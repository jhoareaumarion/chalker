using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #741, ADR 0053: « WOD libre » in steps posts the fields of the session form to its own page. The steps themselves are
// tested in a browser (Chalker.E2E.Tests/StepsTests.cs).
public class StepsTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Address = "/sessions/new/steps";
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    // Its own parser runs no script: what it reads is what a browser without script shows.
    [Fact]
    public async Task Without_script_the_page_says_so_and_leads_to_the_session_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get(Address)).ReadHtml();

        Assert.Equal("La saisie étape par étape a besoin de JavaScript. Le formulaire complet marche sans.", page.QuerySelector("noscript .alert-body")!.TextContent);
        Assert.Equal("/sessions/new", page.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.All(page.QuerySelectorAll("#steps-form > section"), s => Assert.True(s.HasAttribute("hidden")));
        Assert.Equal(["amrap", "emom", "for_time", "strength", "accessory", "rest", "free_form"], page.QuerySelectorAll("[data-type]").Select(t => t.GetAttribute("data-type")));
    }

    // #795: the steps open on a Renfo by the address, which the script reads; without script, on the form with a Renfo.
    [Fact]
    public async Task Renfo_libre_is_the_same_page_under_its_name_and_back_to_the_kind_of_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get($"{Address}?type=accessory&from=sessions")).ReadHtml();

        Assert.Equal("Renfo libre", page.QuerySelector("noscript h1")!.TextContent);
        Assert.Equal("/sessions/new?type=accessory&from=sessions", page.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.Equal("/sessions/choose?from=sessions", page.QuerySelector("#steps-form")!.GetAttribute("data-free-back"));
        Assert.Equal(["sets", "rounds"], page.QuerySelectorAll("[data-free] input").Select(i => i.GetAttribute("value")));
        Assert.Equal(["En séries", "En superset"], page.QuerySelectorAll("[data-free] .seg label").Select(l => l.TextContent));
        Assert.Equal("Repos", page.QuerySelector("[data-group] [data-rest]")!.GetAttribute("data-name"));
    }

    [Fact]
    public async Task The_movements_say_how_they_are_counted_loaded_and_otherwise_named()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get(Address)).ReadHtml();

        (string?, string?) Takes(string name) => page.QuerySelector($"[data-group] [data-name='{name}']") is { } t ? (t.GetAttribute("data-count"), t.GetAttribute("data-load")) : (null, null);
        Assert.Equal(("reps", ""), Takes("Burpee"));
        Assert.Equal(("cal", ""), Takes("Row erg"));
        Assert.Equal(("m", ""), Takes("Run"));
        Assert.Equal(("reps", "ball"), Takes("Wall ball"));
        Assert.Equal(("reps", "box"), Takes("Box jump"));
        Assert.Equal(("reps", "kettlebell"), Takes("American kettlebell swing"));
        Assert.Equal(("reps", "barbell"), Takes("Back squat"));
        Assert.Null(page.QuerySelector("[data-group] [data-name='Rest']"));
        Assert.Contains("traction", page.QuerySelector("[data-group] [data-name='Pull-up']")!.GetAttribute("data-key"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_saved_is_the_one_the_session_form_saves()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = await Amrap("12");

        var steps = await browser.Post(Address, await browser.AntiforgeryToken(Address), [.. fields, ("Steps", "{}")]);
        var form = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), fields);

        Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Redirect], [steps.StatusCode, form.StatusCode]);
        await using var scope = _app.Services.CreateAsyncScope();
        var sessions = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters()
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .ToListAsync(TestContext.Current.CancellationToken);
        var saved = sessions.Select(s =>
        {
            var part = Assert.IsType<AmrapPart>(Assert.Single(s.Parts));
            var lines = part.Movements.OrderBy(m => m.Position).Select(m => $"{m.Movement!.Name} {m.Reps} {string.Join('+', m.Quantities.Select(q => $"{q.Value:0} {q.Unit}"))}");
            return $"{s.PerformedOn} {s.PerformedAt} {s.Rpe} {s.Notes} {s.IsPlanned} {part.DurationSeconds} {part.Times} {part.Rounds} {part.ExtraReps} {string.Join('-', part.LastRoundReps!)} {string.Join(", ", lines)}";
        }).ToList();
        Assert.Equal(2, saved.Count);
        Assert.Equal(saved[0], saved[1]);
        Assert.Contains("Sandbag carry 10", saved[0], StringComparison.Ordinal);
    }

    // #748: « Texte libre » is today's part « Libre », without fields and without a score.
    [Fact]
    public async Task A_session_of_a_text_alone_is_saved_and_an_empty_or_too_long_one_is_refused_on_its_field()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken(Address);
        Task<HttpResponseMessage> Post(string text) => browser.Post(Address, token, ("Date", "2026-12-03T18:30"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", text), ("Steps", "{}"));

        foreach (var (text, message) in new[] { (" ", "Décris ce que tu as fait."), (new string('x', SessionPart.DescriptionMaxLength + 1), "La description fait 2000 caractères au plus.") })
        {
            var error = Assert.Single((await (await Post(text)).ReadHtml()).QuerySelectorAll("[data-refused] li"));
            Assert.Equal(("p1-desc", message), (error.GetAttribute("data-field"), error.TextContent));
        }

        var saved = await Post("Mobilité hanches\r\nCourse");

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var part = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Mobilité hanches\nCourse", Assert.IsType<FreeFormPart>(part).Description!.ReplaceLineEndings("\n"));
        var page = await (await browser.Get(Address)).ReadHtml();
        Assert.Equal("2000", page.QuerySelector("#st-text")!.GetAttribute("maxlength"));
    }

    // #742: the step « Une autre partie ? » is in the page, with the limit of the domain and the card the script copies.
    [Fact]
    public async Task The_list_of_the_parts_is_in_the_page_with_the_limit_of_the_domain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get(Address)).ReadHtml();

        Assert.Equal(SessionInput.MaxParts.ToString(System.Globalization.CultureInfo.InvariantCulture), page.QuerySelector("#steps-form")!.GetAttribute("data-max-parts"));
        Assert.Equal("Une autre partie\u202f?", page.QuerySelector("[data-step=parts] h1")!.TextContent);
        Assert.Equal("Ajouter une partie", page.QuerySelector("[data-step=parts] [data-add-part]")!.TextContent.Trim());
        var card = ((AngleSharp.Html.Dom.IHtmlTemplateElement)page.QuerySelector("template[data-copy=listed]")!).Content.TextContent;
        Assert.Contains("Monter", card, StringComparison.Ordinal);
        Assert.Contains("Retirer", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Several_parts_are_saved_in_the_order_they_are_posted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = await Amrap("12");
        var second = fields.Where(f => f.Item1.StartsWith("Parts[0].", StringComparison.Ordinal))
            .Select(f => (f.Item1.Replace("Parts[0]", "Parts[1]", StringComparison.Ordinal), f.Item1 == "Parts[0].DurationMin" ? "20" : f.Item2 == "new:Sandbag carry" ? "new:Bear crawl" : f.Item2));

        var saved = await browser.Post(Address, await browser.AntiforgeryToken(Address), [.. fields, .. second, ("Steps", "{}")]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var session = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().Include(s => s.Parts).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal([720, 1200], session.Parts.OrderBy(p => p.Position).OfType<AmrapPart>().Select(p => p.DurationSeconds));
    }

    [Fact]
    public async Task A_refused_session_comes_back_with_what_the_script_held_and_the_field_of_each_error()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Post(Address, await browser.AntiforgeryToken(Address), [.. await Amrap("500"), ("Steps", "{\"parts\":[\"<b>\"]}")])).ReadHtml();

        Assert.Equal("{\"parts\":[\"<b>\"]}", page.QuerySelector("#steps-form")!.GetAttribute("data-steps"));
        var error = Assert.Single(page.QuerySelectorAll("[data-refused] li"));
        Assert.Equal(("p1-dur-min", "La durée va de 1 à 120 min."), (error.GetAttribute("data-field"), error.TextContent));
        Assert.Equal("Au parc", page.QuerySelector("#notes")!.TextContent);
    }

    // The fields as the script writes them: the tiles left empty are sent empty.
    private async Task<(string, string)[]> Amrap(string minutes)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.Where(m => m.NameKey == "row erg").Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
        return
        [
            ("Date", "2026-12-03T18:30"), ("Notes", "Au parc"), ("Rpe", ""),
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", minutes), ("Parts[0].Times", "2"),
            ("Parts[0].Movements[0]", "new:Sandbag carry"), ("Parts[0].Reps[0]", "10"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", ""), ("Parts[0].Qty[0].Value", ""),
            ("Parts[0].Movements[1]", row.ToString()), ("Parts[0].Reps[1]", ""), ("Parts[0].Qty[1].Line", "1"), ("Parts[0].Qty[1].Unit", "cal"), ("Parts[0].Qty[1].Value", "15"),
            ("Parts[0].Rounds", "4"), ("Parts[0].LastRoundState", "partial"), ("Parts[0].LastRound[0]", ""), ("Parts[0].LastRound[1]", ""),
        ];
    }
}
