using System.Text.RegularExpressions;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #909, ADR 0061 section 5: on the narrowest phone, the card « Avant ta séance » lightens the session before its run;
// the network goes after the tap, and the run, validated offline, is saved lightened once it is back. The server's
// side, the bands and the other suggestions are the Web tests'.
public sealed class RunPrepTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_session_lightened_before_its_run_is_run_and_saved_lightened_even_offline()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await Plan(phone);
        await Nights(phone);
        await page.SetViewportSizeAsync(320, 640);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        var card = page.Locator("#run-start details.prep-fold");
        await Assertions.Expect(card.GetByRole(AriaRole.Img).First).ToHaveAttributeAsync("aria-label", new Regex("^VFC de nuit, moyenne des 7 nuits"));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Commencer quand même" })).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Link, new() { Name = "Alléger la séance" }).ClickAsync();
        await Assertions.Expect(card).ToContainTextAsync("Séance allégée");
        // Applied, the card is folded: the way to undo it is inside.
        await card.Locator("summary").ClickAsync();
        await Assertions.Expect(page.Locator("#run-overview")).ToContainTextAsync("Devil press 20 devient → 17,5 kg");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { Name = "Annuler l’ajustement" })).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        await phone.CutNetwork();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong").Nth(1)).ToHaveTextAsync("17,5");
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToContainTextAsync("Renfo A");

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();

        // The page stays where it was validated; what waited on the phone leaves it.
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToBeHiddenAsync(new() { Timeout = 45_000 });
        await using var scope = phone.App.Services.CreateAsyncScope();
        var loads = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<decimal>(
            "SELECT value AS \"Value\" FROM part_movement_quantities WHERE unit = 'kg'").ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([17.5m], loads);
    }

    /// <summary>A plan of a Renfo part of one set: 12 devil presses of 20 kg, a pair of dumbbells.</summary>
    private static async Task Plan(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        await RunSessionTests.Post(phone,
        [
            ["Date", RunSessionTests.Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Times", "1"],
            ["Parts[0].Movements[0]", press], ["Parts[0].Reps[0]", "12"], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "20"],
        ]);
    }

    /// <summary>35 nights, the last 7 of them 0.75 SD below the 28 before: a suggestion to lighten.</summary>
    private static async Task Nights(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        var athlete = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
        await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);
        var sd = Math.Sqrt(28 * 0.01 / 27);
        for (var i = 0; i < 35; i++)
        {
            var wake = today.AddDays(-i);
            var end = new DateTimeOffset(wake.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero);
            var rmssd = i < 7 ? 60 * Math.Exp(-0.75 * sd) : 60 * Math.Exp(i % 2 == 0 ? 0.1 : -0.1);
            db.Nights.Add(Night.Draw(WearableRecord.Polar, wake, [$"night-{i}"], end.AddHours(-7.5), end, 27000, rmssd, 50));
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
