using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #62: add a movement that is missing from the catalogue.
public class AddMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    // #199: a session written without a network names a movement that was not in the catalogue on the phone.
    [Fact]
    public async Task A_new_movement_of_a_line_is_added_once_or_matched_to_the_one_of_that_name()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        (string, string)[] session = [("Date", "2026-12-01"), ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", "new:Sandbag carry"), ("Parts[0].Movements[1]", "new:sandbag Carry "), ("Parts[0].Movements[2]", "new:THRUSTER")];

        var saved = await browser.Post("/sessions/new", token, session);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var names = await db.Movements.AsNoTracking().Where(m => EF.Functions.ILike(m.Name, "sandbag carry") || EF.Functions.ILike(m.Name, "thruster")).Select(m => m.Name).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["Sandbag carry", "Thruster"], names.Order(StringComparer.Ordinal));
    }

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static readonly (string, string)[] Typed =
    [
        ("Notes", "Bonne séance"),
        ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Échauffement"),
        ("Parts[1].Type", "for_time"), ("Parts[1].Description", "Chipper"), ("Parts[1].CapMin", "15"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "12"), ("Parts[1].TimeSec", "30"),
    ];

    [Fact]
    public async Task A_search_without_a_match_offers_to_add_it_pre_filled_with_the_search()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [.. Typed, ("Parts[1].Picking", "true"), ("Parts[1].Query", "sandbag carry"), ("Action", "mv-search-2")]);

        Assert.Equal("Il manque un mouvement ?", page.QuerySelector("#p2-new h4")!.TextContent);
        Assert.Equal("Sandbag carry", page.QuerySelector("input#p2-new-name")!.GetAttribute("value"));
        Assert.Equal("60", page.QuerySelector("input#p2-new-name")!.GetAttribute("maxlength"));
        Assert.NotNull(page.QuerySelector("button[value='mv-new-2']"));
    }

    [Fact]
    public async Task A_search_with_matches_does_not_offer_to_add()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "lunge"), ("Action", "show")]);

        // #83: the block is in the page for the script, hidden while the search matches.
        Assert.NotNull(page.QuerySelector("#p1-new[hidden]"));
    }

    [Fact]
    public async Task A_new_name_is_added_to_the_catalogue_and_the_part_without_losing_anything_typed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [.. Typed, ("Parts[1].Movements[0]", await Id("thruster")), ("Parts[1].Picking", "true"), ("Parts[1].Query", "sandbag carry"), ("Parts[1].NewName", "  Sandbag carry "), ("Action", "mv-new-2")]);

        Assert.Equal(["Thruster", "Sandbag carry"], page.QuerySelectorAll("#p2-mv ol .row-title").Select(t => t.TextContent));
        Assert.Equal("Sandbag carry a été ajouté au catalogue, dans « Autres mouvements », et à cette partie. Tout le groupe peut maintenant le choisir.", page.QuerySelector("#p2-mv [role=status]")!.TextContent);
        Assert.Null(page.QuerySelector("#p2-pick"));
        Assert.Equal(("Bonne séance", "Échauffement", "Chipper", "12", "30"), (
            page.QuerySelector("textarea#notes")!.TextContent,
            page.QuerySelector("textarea#p1-desc")!.TextContent, page.QuerySelector("textarea#p2-desc")!.TextContent,
            page.QuerySelector("input#p2-time-min")!.GetAttribute("value"), page.QuerySelector("input#p2-time-sec")!.GetAttribute("value")));

        var movement = await Find("sandbag carry");
        Assert.Equal(("Sandbag carry", false), (movement.Name, movement.IsLift));
        Assert.NotNull(movement.CreatedByAthleteId);
    }

    [Fact]
    public async Task Another_athlete_sees_the_added_movement_under_other_movements()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1")]);
        var other = await _app.SignedInBrowser(StubUser.Member("other"));

        var page = await Post(other, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "sandbag"), ("Action", "mv-search-1")]);

        var group = Assert.Single(page.QuerySelectorAll("#p1-pick details.choice-group:not([hidden])"));
        Assert.Equal("Autres mouvements 1", string.Join(' ', group.QuerySelector("summary")!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.Equal("Sandbag carry", group.QuerySelector("label.check")!.TextContent.Trim());
        Assert.Equal("188 mouvements en 5 groupes.", (await Post(other, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Action", "show")])).QuerySelector("#p1-pick [role=status] [data-count]")!.TextContent.Trim());
    }

    [Theory]
    [InlineData("russian KETTLEBELL swing ", "« Russian kettlebell swing » existe déjà dans le catalogue, dans le groupe Haltéro. Tu peux le choisir ci-dessous.", "Haltéro 1")]
    [InlineData("back squat", "« Back squat » existe déjà dans le catalogue, dans le groupe Haltéro. Tu peux le choisir ci-dessous.", "Haltéro 1")]
    [InlineData("pull-up", "« Pull-up » existe déjà dans le catalogue, dans le groupe Gym. Tu peux le choisir ci-dessous.", "Gym 1")]
    public async Task A_name_that_exists_is_refused_and_the_existing_movement_is_shown_to_pick(string name, string message, string group)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "kb swing"), ("Parts[0].NewName", name), ("Action", "mv-new-1")]);

        Assert.Equal(message, page.QuerySelector("#p1-new-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("input#p1-new-name")!.GetAttribute("aria-invalid"));
        var shown = Assert.Single(page.QuerySelectorAll("#p1-pick details.choice-group[open]"));
        Assert.Equal(group, string.Join(' ', shown.QuerySelector("summary")!.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.Equal(187, await Count());
    }

    [Theory]
    [InlineData("x")]
    [InlineData("   ")]
    public async Task A_name_of_the_wrong_length_is_refused(string name)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "emom"), ("Parts[0].Picking", "true"), ("Parts[0].Query", "zz"), ("Parts[0].NewName", name), ("Action", "mv-new-1")]);

        Assert.Equal("Le nom fait de 2 à 60 caractères.", page.QuerySelector("#p1-new-err")!.TextContent);
        Assert.Equal(187, await Count());
    }

    [Fact]
    public async Task An_added_movement_adds_nothing_to_the_muscle_map_and_its_author_is_never_shown()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "2"), ("Parts[0].Picking", "true"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1")]);
        var added = page.QuerySelector("#p1-mv input[type=hidden]")!.GetAttribute("value")!;

        var token = await browser.AntiforgeryToken("/sessions/new");
        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "2"), ("Parts[0].Movements[0]", added));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var detail = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Null(detail.QuerySelector("main .lift-anatomy"));
        Assert.DoesNotContain(StubUser.Member().Name!, detail.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
    }

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await (await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields])).ReadHtml();
    }

    private async Task<string> Id(string nameKey) => (await Find(nameKey)).Id.ToString();

    private async Task<Domain.Movement> Find(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.AsNoTracking()
            .SingleAsync(m => m.NameKey == nameKey, TestContext.Current.CancellationToken);
    }

    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.CountAsync(TestContext.Current.CancellationToken);
    }
}
