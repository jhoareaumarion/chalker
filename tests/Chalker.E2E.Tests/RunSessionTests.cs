using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #265, ADR 0032: the script of the run, on a small phone.
public sealed class RunSessionTests(PostgresServer postgres)
{
    [Fact]
    public async Task An_athlete_runs_a_plan_skips_a_step_and_finds_it_again_after_closing_the_page()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("Libre A");
        await Assertions.Expect(page.Locator("#run-next-name")).ToHaveTextAsync("Repos");
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { Name = "Passer la série" }).ClickAsync();
        // #320: a rest stands between two parts, saying what comes next.
        await Assertions.Expect(page.Locator("#run-sets h2")).ToHaveTextAsync("Puis Libre B");
        await phone.AssertNoHorizontalScroll();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        // #298: the last set of a part leads to the next one.
        await Assertions.Expect(page.Locator("#run-title")).ToHaveTextAsync("Libre B");
        await page.ReloadAsync();

        await Assertions.Expect(page.Locator("#run-title")).ToHaveTextAsync("Libre B");
        await Assertions.Expect(page.Locator("#run-parts button").First).ToHaveClassAsync("run-part done changed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        // #717: the part skipped is a tile that says so.
        var libre = page.Locator("#run-summary .tile").First;
        await Assertions.Expect(libre.Locator(".tile-name")).ToHaveTextAsync("Libre A");
        await Assertions.Expect(libre.Locator(".tile-scheme")).ToHaveTextAsync("–");
        await Assertions.Expect(libre.Locator(".tag")).ToHaveTextAsync("1 passée");
        await phone.AssertNoHorizontalScroll();

        // #266: validating saves a done session holding what was done.
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        // #558: it lands on the page of the session, which is no longer planned.
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
        await Assertions.Expect(page.Locator("main .run-chip")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Retour au calme");
        await Assertions.Expect(page.Locator("main")).Not.ToContainTextAsync("Mobilité");
    }

    // #298: pause, passing a rest, going back, the bubbles of the rounds and a bar that does not move.
    [Fact]
    public async Task The_buttons_of_the_run_keep_their_place_and_a_passed_rest_is_counted_down()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanPresses(phone);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var previous = page.GetByRole(AriaRole.Button, new() { Name = "Série précédente" });
        var rounds = page.GetByRole(AriaRole.Img, new() { Name = "Tour 1 sur 2" });
        await Assertions.Expect(rounds.Locator(".run-bubble")).ToHaveCountAsync(2);
        await Assertions.Expect(previous).ToBeDisabledAsync();
        var place = await done.BoundingBoxAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Pause" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-phase")).ToHaveTextAsync("En pause");
        await page.GetByRole(AriaRole.Button, new() { Name = "Reprendre" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Pause" }).ClickAsync();
        await done.ClickAsync();

        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await Assertions.Expect(page.Locator("#run-sets .run-stepper")).ToHaveCountAsync(0);
        await Assertions.Expect(rounds.Locator(".is-done")).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Passer la série" })).ToBeDisabledAsync();
        Assert.Equal(place!.Y, (await pass.BoundingBoxAsync())!.Y);
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-timer")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^0:0[1-3]$"));
        await pass.ClickAsync();

        // Back over the rest to the set, which is to do again.
        await Assertions.Expect(page.GetByRole(AriaRole.Img, new() { Name = "Tour 2 sur 2" })).ToBeVisibleAsync();
        await previous.ClickAsync();
        await Assertions.Expect(rounds.Locator(".is-done")).ToHaveCountAsync(0);
        await Assertions.Expect(done).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task Quitting_a_begun_run_is_confirmed_and_drops_its_progress()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanCarry(phone);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();

        var quit = page.GetByRole(AriaRole.Link, new() { Name = "Quitter" });
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Quitter sans enregistrer" });
        await quit.ClickAsync();
        await phone.AssertNoHorizontalScroll();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Continuer la séance" }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#run-step")).ToBeVisibleAsync();

        await quit.ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Quitter sans enregistrer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));

        // Still planned, and begun from nothing: there is nothing to confirm any more.
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Commencer" })).ToBeVisibleAsync();
        await quit.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
    }

    // #267: a get-ready countdown before an effort, a beep a second and a higher one at the start.
    [Fact]
    public async Task An_effort_is_announced_by_a_countdown_of_beeps()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        // Notes the pitch of every tone the page plays.
        await page.AddInitScriptAsync("""
            window.tones = [];
            const start = OscillatorNode.prototype.start;
            OscillatorNode.prototype.start = function (when) { window.tones.push(this.frequency.value); start.call(this, when); };
            """);
        await PlanCarry(phone);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        // #268: the 30 s of the carry are planned.
        await Assertions.Expect(page.Locator("#run-elapsed")).ToHaveTextAsync("0:00/0:30");
        await Assertions.Expect(page.Locator("#run-expected")).ToContainTextAsync("Fin prévue à");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lancer le chrono" }).ClickAsync();

        await Assertions.Expect(page.Locator("#run-phase")).ToHaveTextAsync("Prêt ?");
        await Assertions.Expect(page.Locator("#run-phase")).ToHaveTextAsync("À toi", new() { Timeout = 10_000 });
        var tones = await page.EvaluateAsync<int[]>("window.tones");
        Assert.Equal("440 440 440 880", string.Join(' ', tones));
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { Name = "Passer la série" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();

        // Nothing was done: the validation is refused, and says so.
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-problem")).ToContainTextAsync("Rien n’est fait");
    }

    // #333: the plates on the card follow the load as it is corrected.
    [Fact]
    public async Task The_card_of_a_barbell_set_says_the_plates_of_its_load()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var row = (await db.Movements.SingleAsync(m => m.NameKey == "barbell row", TestContext.Current.CancellationToken)).Id.ToString();
            await Post(phone,
            [
                ["Date", Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", row], ["Parts[0].Reps[0]", "12"],
                ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "70"],
            ]);
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        var equipment = page.Locator("#run-start [data-equipment]");
        await Assertions.Expect(equipment.Locator(".gear-bar .gear-name:visible")).ToHaveTextAsync("1 × Barre 20 kg");
        await Assertions.Expect(equipment.Locator(".gears .gear:visible")).ToHaveTextAsync(["2 × 25 kg 1 par côté"]);
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        // #570: the loaded bar is drawn, and its words are its name.
        await Assertions.Expect(page.GetByRole(AriaRole.Img, new() { Name = "25 par côté" })).ToBeVisibleAsync();
        await page.Locator("[data-do=heavier]").ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Img, new() { Name = "25 + 1,25 par côté" })).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
    }

    // #712: a loaded hold has no reps stepper; its load stepper spans the row, so its value is centred above the bar.
    [Fact]
    public async Task The_load_of_a_loaded_hold_is_centred_and_a_set_with_reps_keeps_two_steppers_on_one_row()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var row = (await db.Movements.SingleAsync(m => m.NameKey == "barbell row", TestContext.Current.CancellationToken)).Id.ToString();
            await Post(phone,
            [
                ["Date", Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", row], ["Parts[0].Reps[0]", "12"],
                ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "70"],
                ["Parts[0].Movements[1]", row], ["Parts[0].Reps[1]", ""],
                ["Parts[0].Qty[1].Line", "1"], ["Parts[0].Qty[1].Unit", "kg"], ["Parts[0].Qty[1].Value", "70"],
            ]);
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        // A phone wide enough for two columns (9 rem each): on 360 px the steppers stack and nothing is off centre.
        await page.SetViewportSizeAsync(412, 800);
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();

        // Reps and load: two steppers side by side, the bar below.
        var steppers = page.Locator("#run-sets .run-stepper");
        await Assertions.Expect(steppers).ToHaveCountAsync(2);
        var first = (await steppers.Nth(0).BoundingBoxAsync())!;
        var second = (await steppers.Nth(1).BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(first.Y - second.Y), 0, 2);
        Assert.True(second.X > first.X + first.Width - 2);

        // Skip to the hold: the load stepper alone, centred on the page like the bar under it.
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await Assertions.Expect(steppers).ToHaveCountAsync(1);
        var sets = (await page.Locator("#run-sets").BoundingBoxAsync())!;
        var value = (await steppers.Locator("strong").BoundingBoxAsync())!;
        Assert.InRange(Math.Abs(value.X + value.Width / 2 - (sets.X + sets.Width / 2)), 0, 2);
    }

    // #340: another bar for this run, chosen in its tile; the plates follow it, the profile does not.
    [Fact]
    public async Task The_bar_of_a_run_is_changed_in_its_tile_and_the_plates_follow()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var row = (await db.Movements.SingleAsync(m => m.NameKey == "barbell row", TestContext.Current.CancellationToken)).Id.ToString();
            await Post(phone,
            [
                ["Date", Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", row], ["Parts[0].Reps[0]", "12"],
                ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "70"],
            ]);
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        var equipment = page.Locator("#run-start [data-equipment]");
        var change = page.GetByRole(AriaRole.Button, new() { Name = "Changer de barre" });
        await Assertions.Expect(page.GetByRole(AriaRole.Radio)).ToHaveCountAsync(0);
        await change.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Radio, new() { Name = "20 kg" })).ToBeCheckedAsync();
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Radio, new() { Name = "15 kg" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Radio)).ToHaveCountAsync(0);
        await Assertions.Expect(change).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(equipment.Locator(".gear-bar .gear-name:visible")).ToHaveTextAsync("1 × Barre 15 kg");
        await Assertions.Expect(equipment.GetByText("Disques pour la barre de 15 kg")).ToBeVisibleAsync();
        await Assertions.Expect(equipment.Locator(".gears .gear:visible")).ToHaveTextAsync(["2 × 25 kg 1 par côté", "2 × 2,5 kg 1 par côté"]);
        await phone.AssertNoHorizontalScroll();

        // It holds for the run, a reload included.
        await page.ReloadAsync();
        await Assertions.Expect(equipment.Locator(".gear-bar .gear-name:visible")).ToHaveTextAsync("1 × Barre 15 kg");
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Img, new() { Name = "25 + 2,5 par côté" })).ToBeVisibleAsync();

        // The profile keeps the usual bar.
        await page.GotoAsync("/profile/run");
        await Assertions.Expect(page.Locator("#bar-20")).ToBeCheckedAsync();
    }

    // #715: the rest between two parts shows the equipment of the next one as the tiles of the page before the run.
    [Fact]
    public async Task The_rest_between_two_parts_shows_the_equipment_of_the_next_part_as_tiles_on_the_narrowest_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var carry = (await db.Movements.SingleAsync(m => m.NameKey == "farmer carry", TestContext.Current.CancellationToken)).Id.ToString();
            var row = (await db.Movements.SingleAsync(m => m.NameKey == "barbell row", TestContext.Current.CancellationToken)).Id.ToString();
            await Post(phone,
            [
                ["Date", Soon()],
                ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", carry], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "s"], ["Parts[0].Qty[0].Value", "30"],
                ["Parts[1].Type", "accessory"], ["Parts[1].Movements[0]", row], ["Parts[1].Reps[0]", "12"],
                ["Parts[1].Qty[0].Line", "0"], ["Parts[1].Qty[0].Unit", "kg"], ["Parts[1].Qty[0].Value", "70"],
                ["Parts[2].Type", "accessory"], ["Parts[2].Movements[0]", carry], ["Parts[2].Qty[0].Line", "0"], ["Parts[2].Qty[0].Unit", "s"], ["Parts[2].Qty[0].Value", "30"],
                ["Parts[2].Qty[1].Line", "0"], ["Parts[2].Qty[1].Unit", "kg"], ["Parts[2].Qty[1].Value", "16"],
            ]);
        }

        await page.SetViewportSizeAsync(320, 640);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var rest = page.Locator("#run-sets");
        await FinishCarry(page);

        // A next part with a bar and plates: the tile of the bar without its button, the plates under their heading.
        await Assertions.Expect(rest.GetByRole(AriaRole.Heading, new() { Name = "Puis" })).ToContainTextAsync("Renfo B");
        await Assertions.Expect(rest.Locator(".gear-bar .gear-name:visible")).ToHaveTextAsync("1 × Barre 20 kg");
        await Assertions.Expect(rest.GetByText("Disques pour la barre de 20 kg")).ToBeVisibleAsync();
        await Assertions.Expect(rest.Locator(".gears .gear:visible")).ToHaveTextAsync(["2 × 25 kg 1 par côté"]);
        await Assertions.Expect(rest.GetByRole(AriaRole.Button, new() { Name = "Changer de barre" })).ToHaveCountAsync(0);
        await Assertions.Expect(rest.Locator("[id]")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#run-more")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" })).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
        await AssertWithinThePhone(rest.Locator(".gear:visible"));

        // The next part with other equipment only: its tiles, under no heading of plates.
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        await Assertions.Expect(rest.GetByRole(AriaRole.Heading, new() { Name = "Puis" })).ToContainTextAsync("Renfo C");
        await Assertions.Expect(rest.Locator(".gear-bar")).ToHaveCountAsync(0);
        await Assertions.Expect(rest.Locator(".gears .gear")).ToHaveCountAsync(1);
        await Assertions.Expect(rest.GetByText("Disques pour la barre")).ToHaveCountAsync(0);
        await phone.AssertNoHorizontalScroll();
        await AssertWithinThePhone(rest.Locator(".gear"));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" })).ToBeVisibleAsync();
    }

    private static async Task FinishCarry(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Lancer le chrono" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Partir maintenant" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "J’ai fini" }).ClickAsync();
    }

    private static async Task AssertWithinThePhone(ILocator tiles)
    {
        var page = tiles.First.Page;
        var width = await page.EvaluateAsync<int>("document.documentElement.clientWidth");
        // At the end of the page, the last tile is above the bar of the rest, not under it.
        await page.EvaluateAsync("window.scrollTo(0, document.documentElement.scrollHeight)");
        var bar = (await page.Locator(".actionbar-run:visible").BoundingBoxAsync())!;
        var last = (await tiles.Last.BoundingBoxAsync())!;
        Assert.True(last.Y + last.Height <= bar.Y, $"The last tile ends at {last.Y + last.Height}, under the bar that starts at {bar.Y}.");
        foreach (var tile in await tiles.AllAsync())
        {
            var box = (await tile.BoundingBoxAsync())!;
            Assert.True(box.X >= 0 && box.X + box.Width <= width, $"A tile is cut: {box.X} + {box.Width} > {width}.");
        }
    }

    // #269: a run finished without a network waits, then is sent when there is one again.
    [Fact]
    public async Task An_athlete_runs_and_validates_a_plan_without_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await PlanCarry(phone);
        var run = await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).GetAttributeAsync("href");
        await WaitForTheCopyOf(page, run!);
        await phone.CutNetwork();

        await page.Visit(run!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Lancer le chrono" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Partir maintenant" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "J’ai fini" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-end [data-outbox-pending]")).ToContainTextAsync("Renfo A");

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();

        // Sent, the page reloads by itself: the session is no longer planned, so it goes to its page.
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"), new() { Timeout = 45_000 });
        await Assertions.Expect(page.Locator("main .run-chip")).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        await Assertions.Expect(page.Locator("main h1")).ToBeVisibleAsync();
    }

    // The plan is posted as soon as its form is loaded, so a copy of the list read before it may still be on its way:
    // the copies are made again until they hold the page.
    internal static Task WaitForTheCopyOf(IPage page, string path) =>
        page.EvaluateAsync(
            """
            async (path) => {
              while (!(await caches.match(path, { cacheName: 'chalker-pages' }))) {
                await (await caches.open('chalker-pages')).delete('/_kept');
                // A run started just after a change is not marked done: it is asked again until one is.
                while (!(await caches.match('/_kept', { cacheName: 'chalker-pages' }))) {
                  (await navigator.serviceWorker.ready).active.postMessage('keep');
                  await new Promise((done) => setTimeout(done, 200));
                }
              }
            }
            """,
            path).WaitAsync(TimeSpan.FromMinutes(2));

    /// <summary>A plan of a Renfo part of one carry of 30 s, saved by posting the ordinary form.</summary>
    private static async Task PlanCarry(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var carry = (await db.Movements.SingleAsync(m => m.NameKey == "farmer carry", TestContext.Current.CancellationToken)).Id.ToString();
        await Post(phone,
        [
            ["Date", Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", carry],
            ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "s"], ["Parts[0].Qty[0].Value", "30"],
        ]);
    }

    /// <summary>Saves a plan by posting the ordinary form, then opens its card.</summary>
    internal static async Task Post(Phone phone, string[][] fields)
    {
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.EvaluateAsync(
            """
            async (fields) => {
              const body = new URLSearchParams(fields);
              // Asked of the server: the page on screen may be the phone's copy, which holds no token.
              const form = new DOMParser().parseFromString(await (await fetch('/sessions/new')).text(), 'text/html');
              body.set('__RequestVerificationToken', form.querySelector('form:has(#date) [name=__RequestVerificationToken]').value);
              await fetch('/sessions/new', { method: 'POST', body });
            }
            """,
            fields);
        await page.Visit("/sessions");
        await page.Locator("li.session-fold.planned h2 a").ClickAsync();
    }

    internal static string Soon() => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"))
        .AddMinutes(2).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    /// <summary>A plan of a Renfo part done twice: a set of 12 at 20 kg, then a rest of a minute.</summary>
    private static async Task PlanPresses(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        var rest = (await db.Movements.SingleAsync(m => m.NameKey == "rest", TestContext.Current.CancellationToken)).Id.ToString();
        await Post(phone,
        [
            ["Date", Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Times", "2"],
            ["Parts[0].Movements[0]", press], ["Parts[0].Reps[0]", "12"], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "20"],
            ["Parts[0].Movements[1]", rest], ["Parts[0].Reps[1]", "1:00"],
        ]);
    }

    /// <summary>A plan of two text parts, a minute from now, saved from the ordinary form.</summary>
    private static async Task Plan(IPage page)
    {
        await page.Visit("/sessions/new");
        await page.Locator("#date").FillAsync(Soon());
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Mobilité");
        await page.Locator("button[data-act=add-part]").ClickAsync();
        await page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p2-desc").FillAsync("Retour au calme");
        // #704: the date to come makes the button of the form « Planifier ».
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier", Exact = true }).ClickAsync();
        // Saving leads to the page of the plan (#558).
        await Assertions.Expect(page.Locator("main .stack-sm .tag")).ToHaveTextAsync("Planifiée");
    }
}
