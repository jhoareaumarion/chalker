using Chalker.Web.Tests.Infrastructure;
using System.Text.RegularExpressions;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #570, ADR 0045: « Échec » in the run, the advice after a failed attempt of a PR session, the loaded bar drawn.
public sealed class FailedSetRunTests(PostgresServer postgres)
{
    private static readonly Regex Session = new("/sessions/[0-9a-f-]{36}$");

    [Fact]
    public async Task A_failed_attempt_offers_a_retry_then_a_lower_load_and_the_failed_sets_are_saved_and_told()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanForce(phone, [("5", "50", true), ("3", "70", true), ("1", "100", false), ("1", "105", false), ("1", "107.5", false)]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var fail = page.GetByRole(AriaRole.Button, new() { Name = "Échec" });
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        var advice = page.Locator("#run-advice");

        // « Échec » stands beside the main button, on a warm-up too, which is only noted.
        await Assertions.Expect(fail).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
        await fail.ClickAsync();
        await Assertions.Expect(advice).ToBeHiddenAsync();
        // The rests of the plan start by themselves (#711): 1:30 between warm-up sets, 3:00 before an attempt at 1 rep.
        var timer = page.Locator("#run-timer");
        await Assertions.Expect(timer).ToHaveTextAsync(new Regex("^1:(30|2\\d)$"));
        await phone.AssertNoHorizontalScroll();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").First).ToHaveTextAsync("3");
        await done.ClickAsync();
        await Assertions.Expect(timer).ToHaveTextAsync(new Regex("^(3:00|2:5\\d)$"));
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();

        // The 105 kg attempt, drawn on its bar: 42,5 kg a side, the words are its name.
        var bar = page.Locator("#run-sets .run-plates svg");
        await Assertions.Expect(bar).ToHaveAttributeAsync("aria-label", new Regex(" par côté$"));
        Assert.True(await bar.Locator(".bb-plate").CountAsync() >= 2);
        await phone.AssertNoHorizontalScroll();
        await fail.ClickAsync();
        await Assertions.Expect(advice).ToBeVisibleAsync();
        await Assertions.Expect(advice.Locator(".alert-title")).ToHaveTextAsync("Échec à 105 kg");
        await Assertions.Expect(advice.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Retenter 105 kg", "Baisser à 102,5 kg (−2,5 %)", "Baisser à 100 kg (−5 %)", "Arrêter ce lift"]);
        await Assertions.Expect(done).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();

        // Retry once after 3 minutes: the same load, the attempts planned after it are kept.
        await advice.GetByRole(AriaRole.Button, new() { Name = "Retenter 105 kg" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-timer")).ToHaveTextAsync(new Regex("^(3:00|2:5\\d)$"));
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-hint")).ToHaveTextAsync("Même charge, une seule fois de plus.");
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("105");

        // A retry that fails again offers no retry.
        await fail.ClickAsync();
        await Assertions.Expect(advice.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Baisser à 102,5 kg (−2,5 %)", "Baisser à 100 kg (−5 %)", "Arrêter ce lift"]);
        await Assertions.Expect(advice.Locator("#run-advice-text")).ToContainTextAsync("Tu as déjà retenté");

        // « Série précédente » takes the failure back, to the set.
        await page.GetByRole(AriaRole.Button, new() { Name = "Série précédente" }).ClickAsync();
        await Assertions.Expect(advice).ToBeHiddenAsync();
        await fail.ClickAsync();

        // A lower load ends the lift with that set.
        await advice.GetByRole(AriaRole.Button, new() { Name = "Baisser à 102,5 kg" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-hint")).ToHaveTextAsync("Charge baissée après l’échec.");
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("102,5");
        await done.ClickAsync();

        // The recap lists the failed sets: the warm-up and the two 105 kg.
        await Assertions.Expect(page.Locator("#run-failed-list li")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator("#run-failed")).ToContainTextAsync("Séries en échec");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Session);
        await Assertions.Expect(page.Locator("main ol.sets-view .tag-error")).ToHaveTextAsync(["Échec", "Échec"]);
        await Assertions.Expect(page.Locator("main ol.sets-view li", new() { HasText = "105 kg" })).ToContainTextAsync("Échec");
        // The heaviest set lifted is the record, the failed 105 is not.
        await using var scope = phone.App.Services.CreateAsyncScope();
        var loads = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<string>("SELECT load_kg::text AS \"Value\" FROM rep_max_records").ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["102.50"], loads);
    }

    // #711: the rests are the page's only, so each set is saved at its own place, a retry between two planned attempts included.
    [Fact]
    public async Task A_retry_then_the_next_attempt_are_saved_in_order_past_the_rests()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanForce(phone, [("5", "50", true), ("1", "100", false), ("1", "105", false)]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        var load = page.Locator("#run-sets .run-stepper strong").Nth(1);
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Échec" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retenter 100 kg" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("100");
        await done.ClickAsync();

        // The rest before the next attempt, kept when the page is opened again.
        await Assertions.Expect(page.Locator("#run-timer")).ToHaveTextAsync(new Regex("^(3:00|2:5\\d)$"));
        await page.ReloadAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("105");
        await done.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Session);
        await using var scope = phone.App.Services.CreateAsyncScope();
        var sets = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<string>("SELECT concat(reps, ' ', load_kg, ' ', failed) AS \"Value\" FROM strength_sets ORDER BY position").ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["5 50.00 f", "1 100.00 t", "1 100.00 f", "1 105.00 f"], sets);
    }

    [Fact]
    public async Task Outside_a_PR_session_Echec_only_marks_the_set()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanForce(phone, [("5", "100", false), ("5", "100", false)]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Échec" }).ClickAsync();

        // No rest either: the next set is there at once.
        await Assertions.Expect(page.Locator("#run-advice")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-failed-list li")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("#run-summary")).ToContainTextAsync("Échec");
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task A_failed_attempt_is_kept_by_a_run_validated_without_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await PlanForce(phone, [("3", "50", true), ("1", "100", false), ("1", "105", false)]);
        var run = await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).GetAttributeAsync("href");
        await RunSessionTests.WaitForTheCopyOf(page, run!);
        await phone.CutNetwork();

        await page.Visit(run!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Échec" }).ClickAsync();
        await page.Locator("#run-advice").GetByRole(AriaRole.Button, new() { Name = "Arrêter ce lift" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-failed-list li")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToContainTextAsync("Force A");

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();

        await Assertions.Expect(page).ToHaveURLAsync(Session, new() { Timeout = 45_000 });
        await Assertions.Expect(page.Locator("main ol.sets-view .tag-error")).ToHaveTextAsync(["Échec"], new() { Timeout = 30_000 });
    }

    /// <summary>A plan of one Force part of back squat, saved by posting the ordinary form; its card is open.</summary>
    internal static async Task PlanForce(Phone phone, (string Reps, string Load, bool Warmup)[] sets)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var squat = (await db.Movements.SingleAsync(m => m.NameKey == "back squat", TestContext.Current.CancellationToken)).Id.ToString();
        var fields = new List<string[]>();
        fields.Add(["Date", RunSessionTests.Soon()]);
        fields.Add(["Parts[0].Type", "strength"]);
        fields.Add(["Parts[0].ForceCapMin", "20"]);
        fields.Add(["Parts[0].Lift", squat]);
        for (var i = 0; i < sets.Length; i++)
        {
            fields.Add([$"Parts[0].Sets[{i}].Reps", sets[i].Reps]);
            fields.Add([$"Parts[0].Sets[{i}].Load", sets[i].Load]);
            if (sets[i].Warmup)
            {
                fields.Add([$"Parts[0].Sets[{i}].Warmup", "true"]);
            }
        }

        await RunSessionTests.Post(phone, [.. fields]);
    }
}
