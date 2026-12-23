using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1000, mockup partager-seance: the head of a session's page and the text a done session is shared as.
public sealed class SessionShareTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_done_session_has_the_three_icons_in_its_head_and_its_text_in_the_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var address = await Save(browser, [("Date", "2026-12-03"), ("Notes", "Genou gauche"), ("Rpe", "7"),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "15"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Note", "Pause en bas"),
            .. Enumerable.Range(0, 4).SelectMany(i => new[] { ($"Parts[0].Sets[{i}].Reps", "5"), ($"Parts[0].Sets[{i}].Load", "90"), ($"Parts[0].Sets[{i}].Percent", "75") }),
            ("Parts[0].Sets[4].Reps", "3"), ("Parts[0].Sets[4].Load", "102,5"), ("Parts[0].Sets[4].Percent", "85"),
            ("Parts[1].Type", "rest"), ("Parts[1].Rest", "2:00"),
            ("Parts[2].Type", "amrap"), ("Parts[2].DurationMin", "12"), ("Parts[2].Rounds", "5"), ("Parts[2].ExtraReps", "12"), ("Parts[2].BuyIn", "0"),
            .. await Line(2, 0, "echo bike", unit: "cal", value: "15"), .. await Line(2, 1, "wall ball", "15", "kg", "9"), .. await Line(2, 2, "burpee", "10"), .. await Line(2, 3, "row erg", unit: "cal", value: "15"),
            ("Parts[3].Type", "emom"), ("Parts[3].IntervalSeconds", "60"), ("Parts[3].IntervalCount", "12"), ("Parts[3].TotalReps", "130"),
            .. await Line(3, 0, "echo bike", lasts: "1:00"), .. await Line(3, 1, "american kettlebell swing", unit: "kg", value: "24", lasts: "1:00"),
            .. await Line(3, 2, "burpee", lasts: "0:30"), .. await Line(3, 3, "box jump", unit: "cm", value: "60", lasts: "0:30"),
            ("Parts[4].Type", "for_time"), ("Parts[4].CapMin", "15"), ("Parts[4].Outcome", "capped"), ("Parts[4].RepsMissing", "15"),
            ("Parts[4].BlockRounds[0]", "3"), ("Parts[4].BlockRounds[1]", "2"),
            .. await Line(4, 0, "deadlift", "10", "kg", "80", block: 0), .. await Line(4, 1, "box jump", "15", "cm", "60", block: 0),
            .. await Line(4, 2, "thruster", "20", "kg", "40", block: 1), .. await Line(4, 3, "pull-up", "10", block: 1)]);
        var id = Html.SessionId(address);

        var page = await (await browser.Get(address)).ReadHtml();

        var head = page.QuerySelectorAll("main .session-head .btn");
        Assert.Equal(["Modifier", "Copier la séance pour la partager", "Supprimer"], head.Select(b => b.GetAttribute("aria-label")));
        Assert.All(head, b => Assert.True(b.ClassList.Contains("btn-icon") && b.TextContent.Trim().Length == 0));
        Assert.Equal($"/sessions/{id}/delete", head[2].GetAttribute("href"));
        Assert.Contains("btn-danger", head[2].ClassList);
        // Without the script there is no share button, and nothing of what it shows.
        Assert.True(head[1].HasAttribute("hidden"));
        Assert.True(page.QuerySelector("[data-share-fallback]")!.HasAttribute("hidden"));
        Assert.Null(page.QuerySelector("main .alert-success"));
        Assert.Equal("Séance copiée Colle-la dans ton message.", page.QuerySelector("[data-share-status][role=status]")!.GetAttribute("data-text"));
        Assert.Equal(["Refaire un autre jour"], page.QuerySelectorAll("main .btn-row a").Select(a => a.TextContent.Trim()));
        Assert.Equal(
            """
            Jeu. 3 déc. 2026 · Force 15′ + AMRAP 12′ + EMOM 12′ + For Time · cap 15′

            FORCE 15′
            Back squat
            - 4 × 5 @ 90 kg
            - 1 × 3 @ 102,5 kg

            REPOS 2:00

            AMRAP 12′
            Score : 5t + 12
            Buy-in :
            - Echo bike – 15 cal
            Un tour :
            - 15 Wall ball – 9 kg
            - 10 Burpee
            - Row erg – 15 cal

            EMOM 12′
            Score : 130 reps
            - Echo bike – 1:00
            - American kettlebell swing – 1:00 – 24 kg
            - Burpee – 0:30
            - Box jump – 0:30 – 60 cm

            FOR TIME · cap 15′
            Score : Cap + 15 reps manquantes
            3 rounds :
            - 10 Deadlift – 80 kg
            - 15 Box jump – 60 cm
            Puis 2 rounds :
            - 20 Thruster – 40 kg
            - 10 Pull-up
            """.ReplaceLineEndings("\n"),
            Text(page));
    }

    [Fact]
    public async Task A_renfo_without_effort_keeps_the_three_icons_and_says_its_rounds_pairs_and_sides()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var address = await Save(browser, [("Date", "2026-12-03"), ("Parts[0].Type", "accessory"), ("Parts[0].Times", "3"),
            .. await Line(0, 0, "db bench press", "12", "kg", "22,5"), ("Parts[0].Qty[0].Pair", "true"), .. await Line(0, 1, "db row", "10"),
            ("Parts[1].Type", "free_form"), ("Parts[1].Description", "Footing au parc,\r\npuis étirements.")]);

        var page = await (await browser.Get(address)).ReadHtml();

        Assert.Equal(3, page.QuerySelectorAll("main .session-head .btn").Length);
        Assert.Null(page.QuerySelector("main .score-band .rpe-chip"));
        Assert.Equal("RPE non noté", page.QuerySelector("#effort p.muted")!.TextContent);
        Assert.Equal(
            """
            Jeu. 3 déc. 2026 · 3× Renfo + Libre

            RENFO
            3 rounds :
            - 12 DB Bench press – 2 × 22,5 kg
            - 10 DB Row par bras

            LIBRE
            Footing au parc,
            puis étirements.
            """.ReplaceLineEndings("\n"),
            Text(page));
    }

    [Fact]
    public async Task A_planned_session_has_edit_and_delete_alone_and_no_text()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var address = await Save(browser, [("Date", "2099-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run")]);

        var page = await (await browser.Get(address)).ReadHtml();

        Assert.Equal(["Modifier", "Supprimer"], page.QuerySelectorAll("main .session-head .btn").Select(b => b.GetAttribute("aria-label")));
        Assert.Contains("btn-danger", page.QuerySelectorAll("main .session-head .btn")[1].ClassList);
        Assert.Null(page.QuerySelector("[data-share], [data-share-fallback], [data-share-status]"));
        Assert.DoesNotContain(page.QuerySelectorAll("main .btn-row a"), a => a.GetAttribute("href")!.EndsWith("/delete", StringComparison.Ordinal));
    }

    private static string Text(IHtmlDocument page) => ((IHtmlTextAreaElement)page.QuerySelector("[data-share-fallback] textarea")!).Value;

    private static async Task<string> Save(HttpClient browser, (string, string)[] fields)
    {
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    /// <summary>The fields of one movement line, the <paramref name="line"/>th of its part.</summary>
    private async Task<(string, string)[]> Line(int part, int line, string movement, string reps = "", string unit = "", string value = "", string? lasts = null, int? block = null)
    {
        var p = $"Parts[{part}]";
        List<(string, string)> fields = [($"{p}.Movements[{line}]", await Id(movement)), ($"{p}.Reps[{line}]", reps),
            ($"{p}.Qty[{line}].Line", $"{line}"), ($"{p}.Qty[{line}].Unit", unit), ($"{p}.Qty[{line}].Value", value)];
        if (lasts is not null)
        {
            fields.AddRange([($"{p}.Intervals[{line}].Line", $"{line}"), ($"{p}.Intervals[{line}].Value", lasts)]);
        }

        if (block is { } at)
        {
            fields.Add(($"{p}.BlockOf[{line}]", $"{at}"));
        }

        return [.. fields];
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
