using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #650, ADR 0049: a planned WOD is one step of the run, and its score is asked, and required, at the end.
public sealed class RunWodTests(PostgresServer postgres)
{
    [Fact]
    public async Task An_athlete_runs_a_planned_wod_and_enters_its_score_at_the_end()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(phone, withForTime: true);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();

        // One step, whatever its lines: what it asks, its lines, and « Terminé » alone.
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("AMRAP 14 min");
        await Assertions.Expect(page.Locator("#run-target")).ToHaveTextAsync("Le plus de tours possible");
        await Assertions.Expect(page.Locator("#run-wod-note")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#run-wod .movement-lines li")).ToHaveTextAsync(["15 Wall ball – 9 kg", "10 Burpee"]);
        await Assertions.Expect(page.Locator("#run-row")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#run-timer")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();

        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("For Time · cap 12 min");
        await Assertions.Expect(page.Locator("#run-next-name")).ToHaveTextAsync("Ton score");
        await Assertions.Expect(page.Locator("#run-wod .movement-lines li")).ToHaveTextAsync(["21-15-9 thrusters, pull-ups"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();

        // Nothing goes on without every score.
        var score = page.Locator("#run-score");
        await Assertions.Expect(score.Locator("h1")).ToHaveTextAsync("Ton score");
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        var summary = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(summary.Locator(".alert-title")).ToHaveTextAsync("Il manque 2 scores.");
        await Assertions.Expect(summary.Locator("a")).ToHaveTextAsync(
            ["AMRAP A · 14 min : Indique au moins un tour complet ou une rep.", "For Time B · cap 12 min : Indique ton temps."]);
        await Assertions.Expect(score.Locator("[data-error]:visible")).ToHaveCountAsync(2);
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Tours complets" }).FillAsync("6");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Wall ball" }).FillAsync("12");
        await Assertions.Expect(score.Locator("output[data-extra]")).ToHaveTextAsync("12");

        // #812: the time is typed as digits; 75 seconds are a minute more once the field is left.
        var time = page.GetByRole(AriaRole.Textbox, new() { Name = "Temps" });
        await time.PressSequentiallyAsync("1275");
        await Assertions.Expect(time).ToHaveValueAsync("12:75");
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await Assertions.Expect(time).ToHaveValueAsync("13:15");
        await Assertions.Expect(summary.Locator("a")).ToHaveTextAsync(
            ["For Time B · cap 12 min : Le temps dépasse le time cap. Corrige le temps ou le cap, ou choisis « Cap atteint »."]);
        await summary.Locator("a").ClickAsync();
        await Assertions.Expect(time).ToBeFocusedAsync();
        await time.FillAsync("448");
        await Assertions.Expect(time).ToHaveValueAsync("4:48");

        // What is typed is kept with the progress of the run.
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Wall ball" })).ToHaveValueAsync("12");
        await Assertions.Expect(time).ToHaveValueAsync("4:48");
        await Assertions.Expect(score.Locator("output[data-extra]")).ToHaveTextAsync("12");
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();

        var summaryList = page.Locator("#run-summary");
        await Assertions.Expect(summaryList).ToContainTextAsync("6t + 12");
        // #717: the tiles of a round, as the session's card shows them.
        await Assertions.Expect(summaryList.Locator(".tile .tile-name")).ToHaveTextAsync(["Wall ball", "Burpee"]);
        await Assertions.Expect(summaryList.Locator(".tile .tile-scheme")).ToHaveTextAsync(["15 · 9\u00a0kg", "10"]);
        await Assertions.Expect(summaryList.Locator(".tile svg.lift-picto use").First).ToHaveAttributeAsync("href", "#fig-wall-ball");
        await Assertions.Expect(summaryList).ToContainTextAsync("4:48");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Revenir au score" })).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
        await Assertions.Expect(page.Locator("main .score-hero")).ToContainTextAsync("6t + 12");
        await Assertions.Expect(page.Locator("main .score-hero")).ToContainTextAsync("4:48");
        await Assertions.Expect(page.Locator("main .run-chip")).ToHaveCountAsync(0);
    }

    // #749: a For Time stopped by its cap asks the reps missing, at least one, and says them so.
    [Fact]
    public async Task A_for_time_stopped_by_its_cap_is_scored_in_reps_missing()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(phone, withForTime: true);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("For Time · cap 12 min");
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();

        var score = page.Locator("#run-score");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Tours complets" }).FillAsync("6");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Tour complet" }).CheckAsync();
        await page.GetByRole(AriaRole.Radio, new() { Name = "Cap atteint" }).CheckAsync();
        var missing = page.GetByRole(AriaRole.Textbox, new() { Name = "Reps manquantes" });
        await Assertions.Expect(page.GetByText("Les reps qu’il te restait quand le cap a sonné.")).ToBeVisibleAsync();
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await Assertions.Expect(score.Locator("[data-error]:visible")).ToHaveTextAsync("Indique les reps manquantes au cap.");
        await missing.FillAsync("0");
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await Assertions.Expect(score.Locator("[data-error]:visible")).ToHaveTextAsync("Les reps manquantes sont un nombre entier, 1 ou plus.");
        await phone.AssertNoHorizontalScroll();
        await missing.FillAsync("15");
        await score.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();

        await Assertions.Expect(page.Locator("#run-summary")).ToContainTextAsync("Cap + 15 reps manquantes");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
        await Assertions.Expect(page.Locator("main .score-hero")).ToContainTextAsync("Cap + 15 reps manquantes");
    }

    // #269, #570: a run finished without a network waits in the outbox, the score of its WOD and its failed attempt with it.
    [Fact]
    public async Task A_planned_wod_and_a_failed_attempt_run_without_network_are_sent_with_the_score()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await Plan(phone, withForTime: false, await FailedSetRunTests.ForceFields(phone, 1, [("3", "50", true), ("1", "100", false), ("1", "105", false)]));
        var run = await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).GetAttributeAsync("href");
        await RunSessionTests.WaitForTheCopyOf(page, run!);
        await phone.CutNetwork();

        await page.Visit(run!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Échec" }).ClickAsync();
        await page.Locator("#run-advice").GetByRole(AriaRole.Button, new() { Name = "Arrêter ce lift" }).ClickAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Tours complets" }).FillAsync("5");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Tour complet" }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-summary")).ToContainTextAsync("5t");
        await Assertions.Expect(page.Locator("#run-failed-list li")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToContainTextAsync("AMRAP A");

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"), new() { Timeout = 45_000 });
        await Assertions.Expect(page.Locator("main .run-chip")).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        await Assertions.Expect(page.Locator("main .score-hero")).ToContainTextAsync("5t");
        await Assertions.Expect(page.Locator("main ol.sets-view .tag-error")).ToHaveTextAsync(["Échec"]);
    }

    /// <summary>A plan of an AMRAP of two lines, then a For Time or the fields given, saved by posting the ordinary form.</summary>
    private static async Task Plan(Phone phone, bool withForTime, string[][]? then = null)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var wallBall = (await db.Movements.SingleAsync(m => m.NameKey == "wall ball", TestContext.Current.CancellationToken)).Id.ToString();
        var burpee = (await db.Movements.SingleAsync(m => m.NameKey == "burpee", TestContext.Current.CancellationToken)).Id.ToString();
        string[][] amrap =
        [
            ["Date", RunSessionTests.Soon()], ["Parts[0].Type", "amrap"], ["Parts[0].DurationMin", "14"],
            ["Parts[0].Movements[0]", wallBall], ["Parts[0].Reps[0]", "15"], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "9"],
            ["Parts[0].Movements[1]", burpee], ["Parts[0].Reps[1]", "10"],
        ];
        string[][] forTime = [["Parts[1].Type", "for_time"], ["Parts[1].CapMin", "12"], ["Parts[1].Description", "21-15-9 thrusters, pull-ups"]];
        await RunSessionTests.Post(phone, [.. amrap, .. withForTime ? forTime : then ?? []]);
    }
}
