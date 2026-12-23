using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #616, ADR 0047: an attempt whose prescription differs from its version's is « modifié » on its card and on its page,
// derived on each view from the athlete's current « Homme » / « Femme » choice.
public class BenchmarkModifiedTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Fran = "/sessions/new?benchmark=fran&version=rx";
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task An_attempt_saved_untouched_from_the_filled_form_is_titled_with_its_version_and_is_not_modified()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, []);

        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("li.session-fold")!;
        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Equal("Fran · Rx", card.QuerySelector(".item-title a")!.FirstChild!.TextContent);
        Assert.Equal("Fran · Rx", card.QuerySelector(".part-label .part-kind")!.TextContent);
        Assert.Equal("Fran · Rx", card.QuerySelector("section.part-tiles")!.GetAttribute("aria-label"));
        Assert.Equal(["21-15-9 · 43 kg", "21-15-9"], card.QuerySelectorAll(".tile-scheme").Select(t => t.TextContent));
        // One part: the score alone in the band, as for any session.
        Assert.Null(card.QuerySelector(".score-band .score-kind"));
        Assert.Equal("Fran · Rx", page.QuerySelector("main h1")!.TextContent);
        foreach (var shown in new[] { card, page.QuerySelector("main")! })
        {
            Assert.Null(shown.QuerySelector(".tag-modified"));
            Assert.Empty(shown.QuerySelectorAll(".changed, .was, .alert-warn"));
        }

        Assert.DoesNotContain("modifié", card.QuerySelector(".item-title a")!.TextContent);
    }

    [Fact]
    public async Task A_changed_load_marks_the_card_and_the_page_with_what_was_changed()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, await ChangeLoad(browser, "35"));

        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("li.session-fold")!;
        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Equal("modifié", card.QuerySelector(".session-head > .tag-modified")!.TextContent);
        Assert.Equal("Fran · Rx", card.QuerySelector(".item-title a")!.FirstChild!.TextContent);
        Assert.Contains(", modifié", card.QuerySelector(".item-title a .visually-hidden")!.TextContent);
        Assert.Equal(["35 kg"], card.QuerySelectorAll(".tile-scheme .changed").Select(c => c.TextContent));
        Assert.Equal("modifié", page.QuerySelector(".back-title .tag-modified")!.TextContent);
        Assert.Equal("Fran · Rx", page.QuerySelector("main h1")!.TextContent);
        var alert = page.QuerySelector(".alert.alert-warn")!;
        Assert.Equal("Modifié par rapport à Fran · Rx", alert.QuerySelector(".alert-title")!.TextContent);
        Assert.Equal("La charge du Thruster.", alert.QuerySelector(".alert-body p:not(.alert-title)")!.TextContent);
        var thruster = page.QuerySelectorAll(".movement-lines .line-body")[0];
        Assert.Equal("35 kg", thruster.QuerySelector(".changed")!.TextContent);
        Assert.Equal("43 kg prescrits", thruster.QuerySelector(".was")!.TextContent);
        Assert.Empty(page.QuerySelectorAll(".movement-lines .line-body")[1].QuerySelectorAll(".changed, .was"));
    }

    [Fact]
    public async Task A_replaced_movement_is_highlighted_with_the_prescribed_one_and_other_reps_mark_the_whole_line()
    {
        var browser = await ChosenBrowser("men");
        var ringRow = await IdOf("Ring row");
        var detail = await Save(browser, new() { ["Parts[0].Movements[1]"] = ringRow.ToString(), ["Parts[0].Reps[1]"] = "10" });

        var page = await (await browser.Get(detail)).ReadHtml();

        var line = page.QuerySelectorAll(".movement-lines .line-body")[1];
        Assert.Equal("10 · 15 · 9 Ring row", line.QuerySelector(".changed")!.TextContent);
        Assert.Equal(["Pull-up prescrit", "21-15-9 prescrits"], line.QuerySelectorAll(".was").Select(w => w.TextContent));
        Assert.Equal("Le mouvement Pull-up, remplacé. Les répétitions du Pull-up.", page.QuerySelector(".alert-body p:not(.alert-title)")!.TextContent);
    }

    [Fact]
    public async Task A_replaced_movement_alone_highlights_its_name_only()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, new() { ["Parts[0].Movements[1]"] = (await IdOf("Ring row")).ToString() });

        var page = await (await browser.Get(detail)).ReadHtml();
        var cards = await (await browser.Get("/sessions")).ReadHtml();

        var line = page.QuerySelectorAll(".movement-lines .line-body")[1];
        Assert.Equal("Ring row", line.QuerySelector(".changed")!.TextContent);
        Assert.Equal("Pull-up prescrit", line.QuerySelector(".was")!.TextContent);
        Assert.Equal(["Ring row"], cards.QuerySelectorAll(".tile-name .changed").Select(c => c.TextContent));
    }

    [Fact]
    public async Task Changing_Homme_or_Femme_re_evaluates_a_past_attempt()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, []);
        Assert.Null((await (await browser.Get(detail)).ReadHtml()).QuerySelector(".tag-modified"));

        await Choose(browser, "women");
        var women = await (await browser.Get(detail)).ReadHtml();
        Assert.Equal("modifié", women.QuerySelector(".back-title .tag-modified")!.TextContent);
        Assert.Equal("La charge du Thruster.", women.QuerySelector(".alert-body p:not(.alert-title)")!.TextContent);
        Assert.Equal("43 kg", women.QuerySelectorAll(".movement-lines .line-body")[0].QuerySelector(".changed")!.TextContent);
        Assert.Equal("29 kg prescrits", women.QuerySelectorAll(".movement-lines .line-body")[0].QuerySelector(".was")!.TextContent);
        Assert.Equal("modifié", (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector(".session-head > .tag-modified")!.TextContent);

        await Choose(browser, "men");
        Assert.Null((await (await browser.Get(detail)).ReadHtml()).QuerySelector(".tag-modified"));
    }

    [Fact]
    public async Task While_no_choice_is_made_loads_are_not_compared_and_anything_else_still_is()
    {
        var browser = await ChosenBrowser("men");
        var loadOnly = await Save(browser, await ChangeLoad(browser, "35"));
        var reps = await Save(browser, new() { ["Parts[0].Reps[1]"] = "20" });
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync("update athletes set sex = null", TestContext.Current.CancellationToken);
        }

        Assert.Null((await (await browser.Get(loadOnly)).ReadHtml()).QuerySelector(".tag-modified"));
        Assert.NotNull((await (await browser.Get(reps)).ReadHtml()).QuerySelector(".tag-modified"));
    }

    [Fact]
    public async Task Another_athletes_attempts_and_choice_are_not_involved()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, await ChangeLoad(browser, "35"));
        var other = await ChosenBrowser("women", "athlete-b");

        var list = await (await other.Get("/sessions")).ReadHtml();

        Assert.Empty(list.QuerySelectorAll("li.session-fold"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.Get(detail)).StatusCode);
        // Her own choice leaves athlete A's attempts as they are.
        Assert.Equal("La charge du Thruster.", (await (await browser.Get(detail)).ReadHtml()).QuerySelector(".alert-body p:not(.alert-title)")!.TextContent);
        var mine = await Save(browser, []);
        Assert.Null((await (await browser.Get(mine)).ReadHtml()).QuerySelector(".tag-modified"));
    }

    [Fact]
    public async Task A_key_the_catalogue_no_longer_knows_leaves_an_ordinary_part_without_a_mark()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, await ChangeLoad(browser, "35"));
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync("update session_parts set benchmark_key = 'removed'", TestContext.Current.CancellationToken);
        }

        var page = await (await browser.Get(detail)).ReadHtml();
        var list = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal("For Time · cap 12′", page.QuerySelector("main h1")!.TextContent);
        Assert.Empty(page.QuerySelectorAll(".tag-modified, .alert-warn, .changed, .was"));
        Assert.Empty(list.QuerySelectorAll(".tag-modified, .changed"));
    }

    // #1000: the text shared says the version, « modifié », the reps once and what was done in place of what.
    [Fact]
    public async Task The_text_of_a_modified_attempt_says_so_and_what_replaces_what()
    {
        var browser = await ChosenBrowser("men");
        var detail = await Save(browser, new() { ["Parts[0].Movements[1]"] = (await IdOf("Ring row")).ToString() });

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Equal(
            "Jeu. 3 déc. 2026 · Fran · Rx\n\nFRAN · Rx · modifié\nScore : 4:31\n21-15-9 :\n- Thruster – 43 kg\n- Ring row (au lieu de Pull-up)",
            ((IHtmlTextAreaElement)page.QuerySelector("[data-share-fallback] textarea")!).Value);
    }

    private async Task<HttpClient> ChosenBrowser(string loads, string subject = "athlete-a")
    {
        var browser = await _app.SignedInBrowser(subject == "athlete-a" ? StubUser.Member() : StubUser.Member(subject, subject));
        await Choose(browser, loads);
        return browser;
    }

    private static async Task Choose(HttpClient browser, string loads) =>
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", loads));

    private async Task<Guid> IdOf(string movement)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.AsNoTracking().Where(m => m.Name == movement).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The value of the load of the Thruster as the form is filled, replaced by <paramref name="kg"/>.</summary>
    private static async Task<Dictionary<string, string>> ChangeLoad(HttpClient browser, string kg)
    {
        var page = await (await browser.Get(Fran)).ReadHtml();
        var load = page.QuerySelectorAll("[name^='Parts[0].Qty'][name$='.Value']").First(i => i.GetAttribute("value") == "43");
        return new() { [load.GetAttribute("name")!] = kg };
    }

    /// <summary>The filled form of Fran as a browser sends it, a result added and some values replaced; the address of the session's page.</summary>
    private static async Task<string> Save(HttpClient browser, Dictionary<string, string> overrides)
    {
        var page = await (await browser.Get(Fran)).ReadHtml();
        var fields = new List<(string Name, string Value)>();
        foreach (var element in page.QuerySelectorAll("form#session-form input[name], form#session-form textarea[name], form#session-form select[name]"))
        {
            var name = element.GetAttribute("name")!;
            switch (element)
            {
                case IHtmlInputElement { Type: "radio" } radio when !radio.IsChecked:
                case IHtmlInputElement { Type: "checkbox" } box when !box.IsChecked:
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

        overrides["Date"] = "2026-12-03T18:30";
        overrides["Parts[0].TimeMin"] = "4";
        overrides["Parts[0].TimeSec"] = "31";
        fields = [.. fields.Where(f => !overrides.ContainsKey(f.Name)), .. overrides.Select(o => (o.Key, o.Value))];
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }
}
