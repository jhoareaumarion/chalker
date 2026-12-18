using Chalker.Web.Tests.Infrastructure;
using System.Text.RegularExpressions;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #571, ADR 0045: the guided search for a first 3RM, from the empty bar, in the run.
public sealed class FirstPrSearchRunTests(PostgresServer postgres)
{
    private static readonly Regex Session = new("/sessions/[0-9a-f-]{36}$");

    [Fact]
    public async Task The_run_asks_the_reps_left_after_each_set_of_3_adds_the_next_load_and_ends_at_1_rep_left_with_the_record()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(phone);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        var question = page.Locator("#run-reserve");
        var load = page.Locator("#run-sets .run-stepper strong").Nth(1);
        var hint = page.Locator("#run-hint");
        var timer = page.Locator("#run-timer");

        // The empty bar for 10 comes first, with no question and no way to stop the search yet.
        await Assertions.Expect(hint).ToHaveTextAsync("Barre à vide, pour chauffer le mouvement.");
        await Assertions.Expect(page.Locator("#run-stop")).ToBeHiddenAsync();
        await done.ClickAsync();
        await Assertions.Expect(question).ToBeHiddenAsync();
        // 2 minutes before the first set of 3, as the plan shows (#711).
        await Assertions.Expect(timer).ToHaveTextAsync(new Regex("^(2:00|1:5\\d)$"));
        await pass.ClickAsync();
        await pass.ClickAsync();

        // The first set of 3: a light load, and the way to stop.
        await Assertions.Expect(load).ToHaveTextAsync("25");
        await Assertions.Expect(hint).ToContainTextAsync("Une charge légère pour commencer");
        await Assertions.Expect(page.Locator("#run-stop")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#run-expected")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await done.ClickAsync();

        // The question: six answers, the set itself and the main button are gone.
        await Assertions.Expect(question).ToBeVisibleAsync();
        await Assertions.Expect(question.Locator("legend")).ToHaveTextAsync("Combien de reps aurais-tu encore pu faire ?");
        await Assertions.Expect(question.GetByRole(AriaRole.Button)).ToHaveTextAsync(["0", "1", "2", "3", "4", "5+"]);
        await Assertions.Expect(question.GetByRole(AriaRole.Button, new() { Name = "1 rep en réserve" })).ToBeVisibleAsync();
        await Assertions.Expect(question.GetByRole(AriaRole.Button, new() { Name = "5 reps ou plus en réserve" })).ToBeVisibleAsync();
        await Assertions.Expect(done).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#run-fail")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();

        // 5 or more left on a press: +5 kg after 2 minutes.
        await question.GetByRole(AriaRole.Button, new() { Name = "5 reps ou plus en réserve" }).ClickAsync();
        await Assertions.Expect(question).ToBeHiddenAsync();
        await Assertions.Expect(timer).ToHaveTextAsync(new Regex("^(2:00|1:5\\d)$"));
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("30");
        await Assertions.Expect(hint).ToHaveTextAsync("+5 kg d’après tes reps en réserve.");
        await done.ClickAsync();

        // 3 left: +2,5 kg after 3 minutes.
        await question.GetByRole(AriaRole.Button, new() { Name = "3 reps en réserve" }).ClickAsync();
        await Assertions.Expect(timer).ToHaveTextAsync(new Regex("^(3:00|2:5\\d)$"));
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("32,5");
        await Assertions.Expect(hint).ToHaveTextAsync("+2,5 kg d’après tes reps en réserve.");

        // « Série précédente » takes the answer back to the question, then the set.
        await page.GetByRole(AriaRole.Button, new() { Name = "Série précédente" }).ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("30");
        await done.ClickAsync();
        await question.GetByRole(AriaRole.Button, new() { Name = "3 reps en réserve" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();

        // 1 left: that was the max. The run ends, says what was found, and the summary tells the answers.
        await question.GetByRole(AriaRole.Button, new() { Name = "1 rep en réserve" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#run-found-list li")).ToHaveTextAsync(["Bench press · Ton premier 3RM : 32,5 kg"]);
        await Assertions.Expect(page.Locator("#run-found-text")).ToHaveTextAsync("Il devient ton PR quand la séance est validée.");
        var summary = page.Locator("#run-summary");
        await Assertions.Expect(summary).ToContainTextAsync("5+ en réserve");
        await Assertions.Expect(summary).ToContainTextAsync("3 en réserve");
        await Assertions.Expect(summary).ToContainTextAsync("1 en réserve");
        await Assertions.Expect(summary).Not.ToContainTextAsync("non faites");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Session);
        Assert.Equal(["3 32.50"], await Records(phone));
        Assert.Equal(["0 10 20.00 ", "1 3 25.00 5", "2 3 30.00 3", "3 3 32.50 1"], await Sets(phone));
    }

    [Fact]
    public async Task A_failed_set_or_the_athlete_stopping_ends_the_search_and_keeps_what_was_found()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(phone);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "4 reps en réserve" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();

        // 4 left: 27,5 kg. The athlete stops there: the set not done is left, the 25 kg is the 3RM.
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("27,5");
        await page.GetByRole(AriaRole.Button, new() { Name = "J’arrête ce lift" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-found-list li")).ToHaveTextAsync(["Bench press · Ton premier 3RM : 25 kg"]);
        await Assertions.Expect(page.Locator("#run-summary")).Not.ToContainTextAsync("non faites");

        // The part opened again to correct it: the 25 kg set was failed after all: no advice, the search ends with « Échec ».
        await page.Locator("#run-summary").GetByRole(AriaRole.Button, new() { Name = "Force A" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-reserve")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("25");
        await page.GetByRole(AriaRole.Button, new() { Name = "Échec" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-advice")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#run-found-list li")).ToHaveTextAsync(["Bench press · Aucune série de 3 complète : pas encore de PR."]);
        await Assertions.Expect(page.Locator("#run-failed-list li")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Session);
        Assert.Empty(await Records(phone));
    }

    [Fact]
    public async Task A_search_validated_without_network_is_kept_in_the_outbox_with_its_answers()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await Plan(phone);
        var run = await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).GetAttributeAsync("href");
        await RunSessionTests.WaitForTheCopyOf(page, run!);
        await phone.CutNetwork();

        await page.Visit(run!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "2 reps en réserve" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("27,5");
        await done.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "0 rep en réserve" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-found-list li")).ToHaveTextAsync(["Bench press · Ton premier 3RM : 27,5 kg"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToContainTextAsync("Force A");

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();

        await Assertions.Expect(page).ToHaveURLAsync(Session, new() { Timeout = 45_000 });
        Assert.Equal(["3 27.50"], await Records(phone));
        Assert.Equal(["0 10 20.00 ", "1 3 25.00 2", "2 3 27.50 0"], await Sets(phone));
    }

    /// <summary>The plan the PR session page writes for a bench press with nothing to estimate it from, saved by posting the form.</summary>
    private static async Task Plan(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var bench = (await db.Movements.SingleAsync(m => m.NameKey == "bench press", TestContext.Current.CancellationToken)).Id.ToString();
        await RunSessionTests.Post(phone, [
            ["Date", RunSessionTests.Soon()],
            ["Parts[0].Type", "strength"], ["Parts[0].ForceCapMin", "15"], ["Parts[0].Lift", bench], ["Parts[0].FirstPrSearch", "true"],
            ["Parts[0].Sets[0].Reps", "10"], ["Parts[0].Sets[0].Load", "20"], ["Parts[0].Sets[0].Warmup", "true"],
            ["Parts[0].Sets[1].Reps", "3"], ["Parts[0].Sets[1].Load", "25"],
        ]);
    }

    private static async Task<List<string>> Records(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(reps, ' ', load_kg) AS \"Value\" FROM rep_max_records ORDER BY load_kg").ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> Sets(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(position, ' ', reps, ' ', load_kg, ' ', reps_in_reserve) AS \"Value\" FROM strength_sets ORDER BY position").ToListAsync(TestContext.Current.CancellationToken);
    }
}
