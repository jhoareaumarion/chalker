using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;
using static Chalker.E2E.Tests.StepsTests;

namespace Chalker.E2E.Tests;

// ADR 0053: the parts entered by lift, by rounds or by blocks: For Time (#744), Force (#745) and Renfo (#746).
public sealed class StepsForceTests(PostgresServer postgres)
{
    // #744: the cap, blocks of rounds, and the reps missing at the cap.
    [Fact]
    public async Task A_for_time_has_a_cap_blocks_of_rounds_and_the_reps_missing_at_the_cap()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterBlocks(page);
        await phone.AssertNoHorizontalScroll();

        // The row of a block opens it again; a block left without a movement is dropped.
        var blocks = page.Locator("[data-step=round] [data-blocks] a");
        await Assertions.Expect(blocks).ToHaveTextAsync(["Bloc 1 · 3 rounds10 Deadlift, 15 Box jump"]);
        await blocks.ClickAsync();
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · For Time · Bloc 1");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("3");
        await Assertions.Expect(blocks).ToHaveTextAsync(["Bloc 2 · 2 rounds20 Thruster"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un autre bloc" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · For Time · Bloc 3");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("1");
        await Continue(page);

        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["For Time · cap 15′"]);
        await Assertions.Expect(page.Locator("[data-listed] .tile-scheme")).ToHaveTextAsync(["3 × 10", "3 × 15 · 60 cm", "2 × 20 · 40 kg"]);
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-step=end] .eyebrow")).ToHaveTextAsync("WOD libre · For Time · cap 15′");
        await Assertions.Expect(page.Locator("#st-p1-missing")).ToBeHiddenAsync();
        await page.Locator("#st-p1-out-capped").CheckAsync();
        await Assertions.Expect(page.Locator("#st-p1-time")).ToBeHiddenAsync();
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-missing-err")).ToHaveTextAsync("Indique les reps manquantes au cap.");
        await page.Locator("#st-p1-missing").FillAsync("14");
        await page.Locator("[data-scores]").GetByRole(AriaRole.Button, new() { Name = "Une rep de plus" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-scores] [data-score]")).ToHaveTextAsync("Cap + 15");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("Cap + 15");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        await Assertions.Expect(page.Locator("main .card h3.label")).ToHaveTextAsync(["3 rounds", "Puis 2 rounds"]);
        var part = Assert.IsType<ForTimePart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal((900, 15, null), (part.TimeCapSeconds, part.RepsMissing, part.RepsAtCap));
        Assert.Equal("3: Deadlift, Box jump | 2: Thruster", BlocksOf(part));

        // Duplicated in the session form, a line stays in its block; a block with no line left is gone once saved.
        await page.Visit(new Uri(page.Url).AbsolutePath + "/edit");
        var lines = page.Locator("#partie-1 .mv-item");
        await Assertions.Expect(page.Locator("#p1-times")).ToBeHiddenAsync();
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("[data-act=mv-dup]").ClickAsync();
        await Assertions.Expect(lines.Locator(".tag:visible")).ToHaveTextAsync(["Bloc 1", "Bloc 1", "Bloc 1", "Bloc 2"]);
        await page.Locator("#p1-b1-rounds").FillAsync("4");
        await lines.Nth(3).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(3).Locator("[data-act=mv-remove]").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-b2-rounds")).ToBeHiddenAsync();
        await page.Locator("#session-form button[type=submit]:visible").Last.ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        part = Assert.IsType<ForTimePart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal(("4: Deadlift, Box jump, Box jump", 15), (BlocksOf(part), part.RepsMissing));
    }

    [Fact]
    public async Task Without_a_cap_the_score_is_a_time_typed_as_digits()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "For Time").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Pas de time cap" }).ClickAsync();
        await AssertStep(page, "Que fait-on dans un round ?");
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "Burpee");
        await Continue(page, "Ajouter");
        await Continue(page);
        // What the rounds lack is said on their field.
        await page.Locator("#st-rounds").FillAsync("0");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-rounds-err")).ToHaveTextAsync("Le nombre de rounds va de 1 à 99.");
        await page.Locator("#st-rounds").FillAsync("5");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["For Time"]);
        await Continue(page);

        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("#st-p1-out-finished")).ToBeHiddenAsync();
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-time-err")).ToHaveTextAsync("Indique ton temps.");
        var time = page.Locator("#st-p1-time");
        foreach (var (digit, shown) in new[] { ("1", "0:01"), ("3", "0:13"), ("4", "1:34"), ("2", "13:42") })
        {
            await time.PressSequentiallyAsync(digit);
            await Assertions.Expect(time).ToHaveValueAsync(shown);
        }

        await time.PressAsync("Backspace");
        await Assertions.Expect(time).ToHaveValueAsync("1:34");
        // 75 seconds are a minute and 15 once the field is left.
        await time.FillAsync("");
        await time.PressSequentiallyAsync("175");
        await Assertions.Expect(time).ToHaveValueAsync("1:75");
        await time.BlurAsync();
        await Assertions.Expect(time).ToHaveValueAsync("2:15");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await Continue(page);

        // A cap given from the summary makes the time too long: the server says it, where the time is.
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("2:15");
        await page.Locator("[data-parts] a.stretched").ClickAsync();
        await AssertStep(page, "Quel time cap ?");
        await page.Locator("[data-wheel=st-duration]").PressAsync("Home");
        await Assertions.Expect(page.Locator("[data-wheel=st-duration]")).ToHaveAttributeAsync("aria-valuenow", "1");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un round ?");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator("#st-p1-time-err")).ToContainTextAsync("Le temps dépasse le time cap.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Date et score");
        await Assertions.Expect(time).ToHaveValueAsync("2:15");
        await time.FillAsync("58");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var part = Assert.IsType<ForTimePart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal((60, 58, "5: Burpee"), (part.TimeCapSeconds, part.TimeSeconds, BlocksOf(part)));
    }

    [Fact]
    public async Task A_for_time_left_on_its_second_block_comes_back_and_waits_without_a_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await EnterBlocks(page);
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · For Time · Bloc 2");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("2");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await page.Locator("#st-p1-time").FillAsync("1342");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await page.Locator("[data-outbox-pending=session] li a").ClickAsync();
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("13:42");
        await Assertions.Expect(page.Locator("[data-parts] .tile-name")).ToHaveTextAsync(["Deadlift", "Box jump", "Thruster"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        // The clock of the server stands still, the phone's does not: the session must not be to come for the server.
        phone.App.Time.Advance(TimeSpan.FromMinutes(5));
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        var part = Assert.IsType<ForTimePart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal((822, "3: Deadlift, Box jump | 2: Thruster"), (part.TimeSeconds, BlocksOf(part)));
    }

    // #748: corrected, a For Time without a cap keeps none, with Enter too, until the athlete gives it one.
    [Fact]
    public async Task A_for_time_without_a_cap_keeps_none_when_it_is_corrected()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "For Time").ClickAsync();
        var none = page.GetByRole(AriaRole.Button, new() { Name = "Pas de time cap" });
        var main = page.Locator("[data-step=time] .btn-primary");
        await Assertions.Expect(main).ToHaveTextAsync("Continuer");
        await none.ClickAsync();
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "Burpee");
        await Continue(page, "Ajouter");
        await Continue(page);
        await Continue(page);
        var title = page.Locator("[data-listed] .part-kind");
        await Assertions.Expect(title).ToHaveTextAsync(["For Time"]);

        await title.ClickAsync();
        await Assertions.Expect(main).ToHaveTextAsync("Pas de time cap");
        await phone.AssertNoHorizontalScroll();
        await page.Locator("#st-dur-15").PressAsync("Enter");
        await AssertStep(page, "Que fait-on dans un round ?");
        await Continue(page);
        await Assertions.Expect(title).ToHaveTextAsync(["For Time"]);

        // The duration shown is taken by the button that says it; another one chosen makes « Continuer » the main button again.
        await title.ClickAsync();
        await Continue(page, "Cap de 15 min");
        await Continue(page);
        await Assertions.Expect(title).ToHaveTextAsync(["For Time · cap 15′"]);
        await title.ClickAsync();
        await Assertions.Expect(main).ToHaveTextAsync("Continuer");
        await none.ClickAsync();
        await Continue(page);
        await Assertions.Expect(title).ToHaveTextAsync(["For Time"]);
        await title.ClickAsync();
        await page.Locator("#st-dur-20").CheckAsync();
        await Assertions.Expect(main).ToHaveTextAsync("Continuer");
        await Continue(page);
        await Continue(page);
        await Assertions.Expect(title).ToHaveTextAsync(["For Time · cap 20′"]);
    }

    // #745: a Force part, lift by lift, each line with its sets, reps and % of 1RM; the load follows the % and may be corrected.
    [Fact]
    public async Task A_force_part_is_entered_lift_by_lift_with_the_load_the_percent_gives()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/new");
        await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = "Back squat" });
        await page.Locator("#reps-1").CheckAsync();
        await page.Locator("#load").FillAsync("120");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.EndsWith("/new", StringComparison.Ordinal));

        await page.Visit(Address);
        await Tile(page, "Force").ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        await Assertions.Expect(page.Locator("[data-wheel=st-duration]")).ToHaveAttributeAsync("aria-valuenow", "15");
        await Assertions.Expect(page.Locator("#st-buy-in")).ToBeHiddenAsync();
        await Continue(page);

        // Lifts only.
        await AssertStep(page, "Quel lift ?");
        await Assertions.Expect(page.Locator("[data-group] a.pick[data-name=Burpee]")).ToBeHiddenAsync();
        await ChooseLift(page, "Back squat");
        await Assertions.Expect(page.Locator("[data-step=series] .eyebrow")).ToHaveTextAsync("Force · Back squat");
        await Assertions.Expect(page.Locator("[data-step=series] [data-lift-max]")).ToHaveTextAsync("1RM 120 kg");
        await Assertions.Expect(page.Locator("#st-load")).ToHaveValueAsync("90");
        await Assertions.Expect(page.Locator("#st-load-hint")).ToHaveTextAsync("75 % de 120 kg, arrondi à 2,5 kg.");
        await page.Locator("#st-pct").FillAsync("85");
        await Assertions.Expect(page.Locator("#st-load")).ToHaveValueAsync("102,5");
        await page.Locator("[data-step=series] [data-more]").Nth(2).ClickAsync();
        await Assertions.Expect(page.Locator("#st-load")).ToHaveValueAsync("107,5");
        // Typing another load keeps the % prescribed.
        await page.Locator("#st-load").FillAsync("100");
        await page.Locator("#st-sets").FillAsync("4");
        await page.Locator("#st-reps").FillAsync("3");
        await phone.AssertNoHorizontalScroll();
        foreach (var (field, value, error) in new[]
        {
            ("st-load", "", "Indique la charge, 0 pour le poids du corps."),
            ("st-pct", "200", "Le pourcentage du 1RM est un nombre entier, de 1 à 150."),
            ("st-reps", "0", "Les reps sont un nombre entier, de 1 à 100."),
            ("st-sets", "21", "Une partie Force a de 1 à 20 séries."),
        })
        {
            var before = await page.Locator($"#{field}").InputValueAsync();
            await page.Locator($"#{field}").FillAsync(value);
            await Continue(page);
            await Assertions.Expect(page.Locator($"#{field}-err")).ToHaveTextAsync(error);
            await page.Locator($"#{field}").FillAsync(before);
            if (field == "st-pct")
            {
                // The % moved the load: the load typed before is typed again.
                await page.Locator("#st-load").FillAsync("100");
            }
        }

        await Continue(page);
        await AssertStep(page, "Back squat");
        await Assertions.Expect(page.Locator("[data-lift-max]:visible")).ToHaveTextAsync("1RM 120 kg");
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["4 × 3 à 90 %"]);
        await Assertions.Expect(page.Locator("[data-sets] .mv-sum")).ToHaveTextAsync(["100 kg"]);

        // Another line, moved up, then corrected: it comes back to the lift.
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter des séries" }).ClickAsync();
        await page.Locator("#st-sets").FillAsync("1");
        await page.Locator("#st-reps").FillAsync("1");
        await page.Locator("#st-pct").FillAsync("95");
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["4 × 3 à 90 %", "1 × 1 à 95 %"]);
        await page.Locator("[data-sets] summary").Nth(1).ClickAsync();
        await page.Locator("[data-sets] li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Monter" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["1 × 1 à 95 %", "4 × 3 à 90 %"]);
        await page.Locator("[data-sets] [data-edit]").Nth(0).ClickAsync();
        await page.Locator("#st-reps").FillAsync("2");
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["1 × 2 à 95 %", "4 × 3 à 90 %"]);
        await phone.AssertNoHorizontalScroll();

        // A lift without a 1RM: the load is typed, the % may be left out, a comma or a dot is the same.
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un autre lift" }).ClickAsync();
        await AssertStep(page, "Quel lift ?");
        await ChooseLift(page, "Push press");
        await Assertions.Expect(page.Locator("[data-step=series] [data-lift-max]")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#st-load-hint")).ToHaveTextAsync("Pas encore de 1RM pour ce lift : saisis la charge.");
        await page.Locator("#st-pct").FillAsync("");
        await page.Locator("#st-load").FillAsync("40.5");
        await Continue(page);
        await AssertStep(page, "Push press");
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["5 × 5"]);
        await Assertions.Expect(page.Locator("[data-sets] .mv-sum")).ToHaveTextAsync(["40,5 kg"]);
        await Continue(page);

        // The tiles: the heaviest line of each lift. No score is asked, the date only.
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["Force 15′"]);
        await Assertions.Expect(page.Locator("[data-listed] .tile-name")).ToHaveTextAsync(["Back squat", "Push press"]);
        await Assertions.Expect(page.Locator("[data-listed] .tile-scheme")).ToHaveTextAsync(["1 × 2", "5 × 5"]);
        await Continue(page);
        await AssertStep(page, "Quelle date ?");
        await Assertions.Expect(page.Locator("[data-scores] > *")).ToHaveCountAsync(0);
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync("Force 15′");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var force = Assert.IsType<StrengthPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal(900, force.CapSeconds);
        Assert.Equal(
            ["2 @ 115 / 95", "3 @ 100 / 90", "3 @ 100 / 90", "3 @ 100 / 90", "3 @ 100 / 90", .. Enumerable.Repeat("5 @ 40.5 / ", 5)],
            force.Sets.OrderBy(s => s.Position).Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Reps} @ {s.LoadKg:0.##} / {s.PrescribedPercent}")));
    }

    // #745: a Force part among others asks the score of the others only, and is corrected from the summary.
    [Fact]
    public async Task A_force_part_among_others_leaves_the_score_to_the_others_and_is_corrected_from_the_summary()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "Force").ClickAsync();
        await Continue(page);
        await ChooseLift(page, "Back squat");
        await page.Locator("#st-load").FillAsync("80");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AssertStep(page, "Et ensuite ?");
        await AddAmrap(page, 12, "Burpee");
        await Continue(page);
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-scores] > *")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("[data-scores] h2").First).ToHaveTextAsync("AMRAP 12′");
        await page.Locator("#st-p2-rounds").FillAsync("5");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync(["Force 15′", "AMRAP 12′"]);

        // A correction made from the summary returns to it.
        await page.Locator("[data-parts] a.stretched").First.ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        await page.Locator("#st-dur-20").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Back squat");
        await page.Locator("[data-sets] [data-edit]").ClickAsync();
        await page.Locator("#st-load").FillAsync("82,5");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync(["Force 20′", "AMRAP 12′"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var parts = (await SavedSession(phone)).Parts.OrderBy(p => p.Position).ToList();
        var force = Assert.IsType<StrengthPart>(parts[0]);
        Assert.Equal(1200, force.CapSeconds);
        Assert.Equal([82.5m, 82.5m, 82.5m, 82.5m, 82.5m], force.Sets.Select(s => s.LoadKg));
        Assert.Equal(5, Assert.IsType<AmrapPart>(parts[1]).Rounds);
    }

    // #745: left on a lift it comes back, a refused cap is said on its step, and it waits without a network.
    [Fact]
    public async Task A_force_part_left_halfway_comes_back_and_waits_without_a_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit(Address);
        await Tile(page, "Force").ClickAsync();
        await Continue(page);
        await ChooseLift(page, "Snatch");
        await page.Locator("#st-load").FillAsync("60");
        await Continue(page);
        await AssertStep(page, "Snatch");

        // Through another page: the same address again is a reload, which goes on without saying so.
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Snatch");
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["5 × 5 à 75 %"]);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("Force");
        // The clock of the server stands still, the phone's does not: the session must not be to come for the server.
        phone.App.Time.Advance(TimeSpan.FromMinutes(5));
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        var force = Assert.IsType<StrengthPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal([(60m, (short?)75)], force.Sets.Select(s => (s.LoadKg, s.PrescribedPercent)).Distinct());
    }

    [Fact]
    public async Task A_force_cap_the_server_refuses_is_said_on_the_step_of_the_time()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "Force").ClickAsync();
        await ForgeDuration(page);
        await ChooseLift(page, "Snatch");
        await page.Locator("#st-load").FillAsync("60");
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await Assertions.Expect(page.Locator("#st-duration-err")).ToHaveTextAsync("Le time cap va de 1 à 120 min.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Quelle durée ?");
        await page.Locator("#st-dur-10").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Snatch");
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal(600, Assert.IsType<StrengthPart>(Assert.Single((await SavedSession(phone)).Parts)).CapSeconds);
    }

    // #746: the rounds of a Renfo in blocks, each movement in reps or in time, and no score.
    [Fact]
    public async Task A_renfo_has_rounds_in_blocks_each_movement_in_reps_or_in_time_and_no_score()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "Renfo").ClickAsync();
        await AssertStep(page, "Que fait-on dans un round ?");
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · Renfo");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("1");
        await page.Locator("#st-rounds").FillAsync("2");
        await page.GetByRole(AriaRole.Button, new() { Name = "Un round de plus" }).ClickAsync();
        await phone.AssertNoHorizontalScroll();

        // A movement that takes reps is in reps or in time, with its load when in reps.
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "DB Row");
        await Assertions.Expect(page.Locator("#st-kind-reps")).ToBeCheckedAsync();
        await Assertions.Expect(page.Locator("[data-of=seconds]")).ToBeHiddenAsync();
        await page.Locator("#st-n").FillAsync("12");
        await page.Locator("[data-of=dumbbell] input[value='22,5']").CheckAsync();
        await page.Locator("[data-of=dumbbell] [data-pair]").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "Ajouter");
        // One held for a time has nothing else to choose.
        await Choose(page, "Plank");
        await Assertions.Expect(page.Locator("[data-of=kind]")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-of=n]")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-of=seconds]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#st-seconds")).ToHaveValueAsync("45");
        // The load of a movement held for a time is optional and starts empty.
        await Assertions.Expect(page.Locator("[data-of=held]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#st-held")).ToHaveValueAsync("");
        await page.Locator("#st-held").FillAsync("10");
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("#st-chosen-h")).ToHaveTextAsync("Dans le round");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un round ?");
        await Assertions.Expect(page.Locator("[data-step=round] [data-lines] .mv-sum")).ToHaveTextAsync(["12 reps · 22,5 kg ×2", "0:45 · 10 kg"]);

        // The second block: one movement that could be in reps is given a time, and the rower is in time.
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un autre bloc" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · Renfo · Bloc 2");
        await page.Locator("#st-rounds").FillAsync("2");
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "Push-up");
        await page.Locator("#st-kind-s").CheckAsync();
        await Assertions.Expect(page.Locator("[data-of=n]")).ToBeHiddenAsync();
        // Back in reps there is no free load, and in time again the one typed comes back empty: nothing is lost or invented.
        await Assertions.Expect(page.Locator("[data-of=held]")).ToBeVisibleAsync();
        await page.Locator("#st-kind-reps").CheckAsync();
        await Assertions.Expect(page.Locator("[data-of=held]")).ToBeHiddenAsync();
        await page.Locator("#st-kind-s").CheckAsync();
        await Assertions.Expect(page.Locator("#st-held")).ToHaveValueAsync("");
        await page.Locator("[data-of=seconds] input[value='30']").CheckAsync();
        await Continue(page, "Ajouter");
        await Choose(page, "Row erg");
        await Assertions.Expect(page.Locator("[data-of=kind]")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-of=unit]")).ToBeHiddenAsync();
        await page.Locator("[data-of=seconds] input[value='60']").CheckAsync();
        await Continue(page, "Ajouter");
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-step=round] [data-lines] .mv-sum")).ToHaveTextAsync(["0:30", "1:00"]);
        await Assertions.Expect(page.Locator("[data-step=round] [data-blocks] a")).ToHaveTextAsync(["Bloc 1 · 3 rounds12 DB Row, 0:45 Plank"]);
        await Continue(page);

        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["Renfo"]);
        await Assertions.Expect(page.Locator("[data-listed] .tile-scheme")).ToHaveTextAsync(["3 × 12 · 22,5 kg ×2", "3 × 0:45 · 10 kg", "2 × 0:30", "2 × 1:00"]);
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        // No score: only the date is asked.
        await AssertStep(page, "Quelle date ?");
        await Assertions.Expect(page.Locator("[data-scores] > *")).ToHaveCountAsync(0);
        await Continue(page);
        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync("Renfo");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("");
        await Assertions.Expect(page.Locator("[data-parts] .tile-scheme")).ToHaveTextAsync(["3 × 12 · 22,5 kg ×2", "3 × 0:45 · 10 kg", "2 × 0:30", "2 × 1:00"]);
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        await Assertions.Expect(page.Locator("main .card h3.label")).ToHaveTextAsync(["3 rounds", "Puis 2 rounds"]);
        var part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal([3, 2], part.BlockRounds!);
        Assert.Equal(1, part.Times);
        Assert.Equal(RenfoLines, RenfoOf(part));

        // The session form keeps the blocks and each line in time, and corrects the rounds.
        await page.Visit(new Uri(page.Url).AbsolutePath + "/edit");
        await Assertions.Expect(page.Locator("#p1-b1-rounds")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#p1-b1-rounds")).ToHaveValueAsync("3");
        await Assertions.Expect(page.Locator("#p1-b2-rounds")).ToHaveValueAsync("2");
        await Assertions.Expect(page.Locator("#p1-times")).ToBeHiddenAsync();
        await page.Locator("#p1-b2-rounds").FillAsync("4");
        await page.Locator("#session-form button[type=submit]:visible").Last.ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal([3, 4], part.BlockRounds!);
        Assert.Equal(RenfoLines, RenfoOf(part));

        // The time of the plank, kept beside its load, is shown; moving the line takes both with it and a corrected load and time are saved.
        await page.Visit(new Uri(page.Url).AbsolutePath + "/edit");
        await Assertions.Expect(page.Locator("#p1-mv2-q2-value")).ToHaveValueAsync("45");
        var lines = page.Locator("#partie-1 .mv-item");
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("[data-act=mv-up]").ClickAsync();
        await Assertions.Expect(lines.First).ToHaveAttributeAsync("data-name", "Plank");
        await Assertions.Expect(page.Locator("#p1-mv1-q2-value")).ToHaveValueAsync("45");
        await lines.First.Locator(".mv-head").ClickAsync();
        await page.Locator("#p1-mv1-q1-value").FillAsync("12");
        await page.Locator("#p1-mv1-q2-value").FillAsync("50");
        await page.Locator("#session-form button[type=submit]:visible").Last.ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal([3, 4], part.BlockRounds!);
        Assert.Equal("Plank - 12kg 50s b0 | DB Row 12 22.5kg×2 b0 | Push-up - 30s b1 | Row erg - 60s b1", RenfoOf(part));
    }

    // #746: one block is the Renfo of before with its number of times; it comes back when left and is corrected from the summary.
    [Fact]
    public async Task A_renfo_of_one_block_comes_back_when_left_and_is_saved_as_its_number_of_times()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "Renfo").ClickAsync();
        await page.Locator("#st-rounds").FillAsync("3");
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "DB Row");
        await Continue(page, "Ajouter");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un round ?");

        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Que fait-on dans un round ?");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("3");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["3× Renfo"]);
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync("3× Renfo");

        // A correction made from the summary returns to it.
        await page.Locator("[data-parts] a.stretched").ClickAsync();
        await AssertStep(page, "Que fait-on dans un round ?");
        await page.Locator("#st-rounds").FillAsync("4");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync("4× Renfo");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal(4, part.Times);
        Assert.Null(part.BlockRounds);
        Assert.Equal("DB Row", Assert.Single(part.Lines())[0].Movement!.Name);
        await Assertions.Expect(page.Locator("main .card .part-kind")).ToHaveTextAsync("4× Renfo");
    }
}
