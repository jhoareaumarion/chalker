using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #741, ADR 0053: an AMRAP entered one step at a time, saved like one from the session form.
public sealed class StepsTests(PostgresServer postgres)
{
    internal const string Address = "/sessions/new/steps";

    [Fact]
    public async Task An_amrap_is_entered_step_by_step_and_going_back_loses_nothing()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/choose/wod");
        await page.Visit(Address);
        await AssertStep(page, "Par quoi ça commence ?");
        await phone.AssertNoHorizontalScroll();
        await Tile(page, "AMRAP").ClickAsync();

        // The tiles and the wheel show one value, whichever was touched.
        await AssertStep(page, "Quelle durée ?");
        var wheel = page.Locator("[data-wheel=st-duration]");
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuenow", "12");
        await page.Locator("#st-dur-20").CheckAsync();
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuenow", "20");
        await wheel.PressAsync("ArrowUp");
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuetext", "21 min");
        await Assertions.Expect(page.Locator("input[name=st-dur]:checked")).ToHaveCountAsync(0);
        var touch = await Touch.Start(page);
        // #773: the whole frame scrolls, and a tap beside the number chooses its row.
        var frame = page.Locator(".wheel", new() { Has = wheel });
        await Touch.Center(frame);
        var box = (await frame.BoundingBoxAsync())!;
        foreach (var x in new[] { box.X + 10, box.X + box.Width - 10 })
        {
            await page.Locator("#st-dur-20").CheckAsync();
            await Touch.Swipe(touch, x, box.Y + 100, x, box.Y + 30);
            await Assertions.Expect(wheel).Not.ToHaveAttributeAsync("aria-valuenow", "20");
        }

        await page.Locator("#st-dur-20").CheckAsync();
        await frame.ClickAsync(new() { Position = new() { X = 10, Y = 20 } });
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuenow", "19");
        await page.Locator("#st-dur-12").CheckAsync();

        // A refused value is said on its own page.
        await page.Locator("#st-times").FillAsync("11");
        await Continue(page);
        await AssertStep(page, "Quelle durée ?");
        await Assertions.Expect(page.Locator("#st-times-err")).ToHaveTextAsync("Le nombre de fois va de 1 à 10.");
        await page.Locator("#st-times").FillAsync("1");
        await page.GetByRole(AriaRole.Button, new() { Name = "Une fois de plus" }).ClickAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        // A search without accents, by another name; the figures are asked at once, only those the movement takes.
        await AssertStep(page, "Quels mouvements ?");
        await page.Locator("#st-q").FillAsync("tractión");
        await Assertions.Expect(page.Locator("[data-group] a.pick:visible", new() { HasText = "Pull-up" }).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-group] a.pick[data-name=Burpee]")).ToBeHiddenAsync();
        await Choose(page, "American kettlebell swing");
        await Assertions.Expect(page.Locator("[data-of=kettlebell]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-of=seconds]")).ToBeHiddenAsync();
        await page.Locator("#st-n").FillAsync("0");
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("#st-n-err")).ToHaveTextAsync("Indique de 1 à 999 reps.");
        await page.Locator("#st-quick-15").CheckAsync();
        await Assertions.Expect(page.Locator("#st-n")).ToHaveValueAsync("15");
        await page.Locator("[data-of=kettlebell] input[value='24']").CheckAsync();
        await page.Locator("[data-of=kettlebell] [data-pair]").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("#st-q")).ToHaveValueAsync("");
        await Assertions.Expect(page.Locator("[data-chosen] .pick-note")).ToHaveTextAsync(["15 reps · 24 kg ×2"]);
        await Choose(page, "Row erg");
        await Assertions.Expect(page.Locator("[data-of=kettlebell]")).ToBeHiddenAsync();
        await Continue(page, "Ajouter");
        await Choose(page, "Burpee");
        await Continue(page, "Ajouter");
        await Continue(page);

        await AssertStep(page, "Que fait-on dans un tour ?");
        await Assertions.Expect(page.Locator("[data-lines] .row-title")).ToHaveTextAsync(["American kettlebell swing", "Row erg", "Burpee"]);
        await Assertions.Expect(page.Locator("[data-lines] .mv-sum")).ToHaveTextAsync(["15 reps · 24 kg ×2", "10 cal", "10 reps"]);
        await page.Locator("[data-lines] summary").Nth(2).ClickAsync();
        await page.Locator("[data-lines] li").Nth(2).GetByRole(AriaRole.Button, new() { Name = "Monter" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-lines] .row-title")).ToHaveTextAsync(["American kettlebell swing", "Burpee", "Row erg"]);
        // Correcting a line comes back to the list.
        await page.Locator("[data-lines] [data-edit]").Nth(2).ClickAsync();
        await page.Locator("#st-n").FillAsync("20");
        await Continue(page, "Enregistrer");
        await Assertions.Expect(page.Locator("[data-lines] .mv-sum").Nth(2)).ToHaveTextAsync("20 cal");
        await phone.AssertNoHorizontalScroll();

        // The back button of the phone goes one step back, and what was entered is there.
        await page.GoBackAsync();
        await AssertStep(page, "Quels mouvements ?");
        await page.GoBackAsync();
        await AssertStep(page, "Quelle durée ?");
        await Assertions.Expect(page.Locator("#st-times")).ToHaveValueAsync("2");
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuenow", "12");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un tour ?");
        await Continue(page);

        // The part is listed as in « Séances », its tiles as the summary shows them.
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-step=parts] .eyebrow")).ToHaveTextAsync("WOD libre · 1 partie");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["2× AMRAP 12′"]);
        await Assertions.Expect(page.Locator("[data-listed] .tile-scheme")).ToHaveTextAsync(["15 · 24 kg ×2", "10", "20 cal"]);
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-step=end] .eyebrow")).ToHaveTextAsync("WOD libre · 2× AMRAP 12′");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-rounds-err")).ToHaveTextAsync("Indique au moins un tour complet ou une rep.");
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#st-p1-lr1").FillAsync("16");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-tiles-err")).ToHaveTextAsync("American kettlebell swing : un nombre entier de 0 à 15.");
        await page.Locator("#st-p1-lr1").FillAsync("12");
        await Assertions.Expect(page.Locator("[data-score]")).ToHaveTextAsync("5t + 12");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await page.Locator("#rpe-7").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync("2× AMRAP 12′");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("5t + 12");
        await Assertions.Expect(page.Locator("[data-parts] .tile-scheme")).ToHaveTextAsync(["15 · 24 kg ×2", "10", "20 cal"]);
        await Assertions.Expect(page.Locator("[data-rpe-words]")).ToHaveTextAsync("Assez difficile");
        await page.Locator("#notes").FillAsync("Au parc");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var (session, part) = await Saved(phone);
        Assert.Equal((false, (short?)7, "Au parc"), (session.IsPlanned, (short?)session.Rpe, session.Notes));
        Assert.Equal((720, 2, 5, 12), (part.DurationSeconds, (int)part.Times, part.Rounds, part.ExtraReps));
        Assert.Equal([12, 0, 0], part.LastRoundReps!);
        var lines = part.Movements.OrderBy(m => m.Position).ToList();
        Assert.Equal([15, 10, null], lines.Select(l => (int?)l.Reps));
        Assert.Equal((QuantityUnit.Kg, 24m, true), lines[0].Quantities.Select(q => (q.Unit, q.Value, q.Pair)).Single());
        Assert.Empty(lines[1].Quantities);
        Assert.Equal((QuantityUnit.Cal, 20m, false), lines[2].Quantities.Select(q => (q.Unit, q.Value, q.Pair)).Single());

        // Saved, it is no draft any more.
        await page.Visit(Address);
        await AssertStep(page, "Par quoi ça commence ?");
        await Assertions.Expect(page.Locator("[data-draft-notice]")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task The_score_is_a_number_of_reps_or_a_total_under_a_round_and_the_edit_form_keeps_the_total()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterRound(page);

        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#st-p1-last-total").CheckAsync();
        await Assertions.Expect(page.Locator("#st-p1-extra-hint")).ToHaveTextAsync("Moins de 10, un tour entier.");
        await page.Locator("#st-p1-extra").FillAsync("10");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-extra-err")).ToHaveTextAsync("Les reps du tour incomplet restent en dessous d’un tour entier.");
        await page.Locator("#st-p1-extra").FillAsync("8");
        await Assertions.Expect(page.Locator("[data-score]")).ToHaveTextAsync("5t + 8");

        await page.Locator("#st-p1-in-reps").CheckAsync();
        await Assertions.Expect(page.Locator("#st-p1-rounds")).ToBeHiddenAsync();
        await page.Locator("#st-p1-total").FillAsync("87");
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("87 reps");
        await Assertions.Expect(page.Locator("[data-rpe-words]")).ToHaveTextAsync("Non noté");

        // Corrected from the summary, the score comes back to it.
        await page.Locator("[data-open=end]").ClickAsync();
        await page.Locator("#st-p1-in-rounds").CheckAsync();
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("5t + 8");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var (session, part) = await Saved(phone);
        Assert.Equal((5, 8, null), (part.Rounds, part.ExtraReps, part.LastRoundReps));
        Assert.Null(session.Rpe);

        await page.Visit($"/sessions/{session.Id}/edit");
        await Assertions.Expect(page.Locator("#p1-lr-total")).ToBeCheckedAsync();
        await Assertions.Expect(page.Locator("#p1-reps")).ToHaveValueAsync("8");
        await Assertions.Expect(page.Locator("#p1-reps")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#partie-1 .last-round .tiles-nav")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await page.Locator("#p1-lr-partial").CheckAsync();
        await Assertions.Expect(page.Locator("#p1-reps")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#p1-lr1")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_wod_to_come_asks_neither_score_nor_RPE_and_is_planned()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterRound(page);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#date").FillAsync(InDays(phone, 2));
        await AssertStep(page, "Quelle date ?");
        await Assertions.Expect(page.Locator("#st-p1-rounds")).ToBeHiddenAsync();
        await Continue(page);

        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("");
        await Assertions.Expect(page.Locator("[data-open=rpe]")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var (session, part) = await Saved(phone);
        Assert.True(session.IsPlanned);
        Assert.Equal((null, null, null), (part.Rounds, part.ExtraReps, session.Rpe));
    }

    [Fact]
    public async Task Left_halfway_it_is_taken_up_again_and_without_a_network_it_waits_with_its_new_movement()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit(Address);
        await Tile(page, "AMRAP").ClickAsync();
        await Continue(page);
        await page.Locator("#st-q").FillAsync("sandbag carry");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter « sandbag carry » au catalogue" }).ClickAsync();
        await AssertStep(page, "Sandbag carry");
        await Continue(page, "Ajouter");
        await AssertStep(page, "Quels mouvements ?");

        // The long form has its own draft.
        await page.Visit("/sessions/new");
        await Assertions.Expect(page.Locator("[data-draft-notice]")).ToHaveCountAsync(0);
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Quels mouvements ?");
        await Assertions.Expect(page.Locator("[data-chosen] .pick-name")).ToHaveTextAsync("Sandbag carry");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await page.Locator("#st-p1-rounds").FillAsync("4");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        var waiting = page.Locator("[data-outbox-pending=session] li");
        await Assertions.Expect(waiting).ToContainTextAsync("AMRAP");

        // Opened from the list before it is sent, it is as it was entered.
        await waiting.Locator("a").ClickAsync();
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("4t");
        await page.Locator("#notes").FillAsync("Au parc");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        // The clock of the server stands still, the phone's does not: the session must not be to come for the server.
        phone.App.Time.Advance(TimeSpan.FromMinutes(5));
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        var (session, part) = await Saved(phone);
        Assert.Equal((4, "Au parc", "Sandbag carry"), (part.Rounds, session.Notes, part.Movements.Single().Movement!.Name));
    }

    [Fact]
    public async Task What_the_server_refuses_is_said_on_its_step_with_everything_still_entered()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterRound(page);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await Continue(page);
        await Continue(page);
        // A value the wheel cannot give.
        await page.Locator("[data-parts] a.stretched").ClickAsync();
        await ForgeDuration(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await Assertions.Expect(page.Locator("#st-duration-err")).ToHaveTextAsync("La durée va de 1 à 120 min.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Quelle durée ?");
        await page.Locator("#st-dur-12").CheckAsync();
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-lines] .row-title")).ToHaveTextAsync("Burpee");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-rounds")).ToHaveValueAsync("5");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal(720, (await Saved(phone)).Part.DurationSeconds);
    }

    // #750: the buy-in is entered before the round, and counts nothing in the score.
    // #743: the total, then the movements in turn, each with its duration; the score is one number.
    [Fact]
    public async Task An_emom_has_a_total_movements_with_their_duration_and_one_score()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "EMOM").ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Durée totale" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#st-times")).ToBeHiddenAsync();
        await page.Locator("#st-dur-12").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        // A movement is asked its duration, a minute at first, and its load; never its reps.
        await Choose(page, "American kettlebell swing");
        await Assertions.Expect(page.Locator("[data-of=seconds]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-of=kettlebell]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#st-n")).ToBeHiddenAsync();
        await page.Locator("[data-of=kettlebell] input[value='24']").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("[data-chosen] .pick-note")).ToHaveTextAsync(["1:00 · 24 kg"]);
        await AddTimed(page, "Row erg", null);
        await AddTimed(page, "Burpee", 30);
        await Continue(page);

        // A minute that is not filled is said, then corrected.
        await AssertStep(page, "Que fait-on à chaque minute ?");
        await Assertions.Expect(page.Locator("[data-turn]")).ToBeHiddenAsync();
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-minute-err")).ToHaveTextAsync("Burpee fait 30 s. Les mouvements qui partagent une minute doivent faire 60 s en tout.");
        await phone.AssertNoHorizontalScroll();
        await page.GoBackAsync();
        await AssertStep(page, "Quels mouvements ?");
        await AddTimed(page, "Pull-up", 30);
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-lines] .mv-sum")).ToHaveTextAsync(["1:00 · 24 kg", "1:00", "0:30", "0:30"]);
        await Assertions.Expect(page.Locator("[data-turn] span")).ToHaveTextAsync("Un passage de 3:00");
        await Assertions.Expect(page.Locator("[data-turn] output")).ToHaveTextAsync("4 fois");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["EMOM 12′"]);
        await Continue(page);

        await AssertStep(page, "Date et score");
        var total = page.GetByLabel("Reps et calories en tout");
        await Assertions.Expect(total).ToHaveValueAsync("");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-total-err")).ToHaveTextAsync("Indique ton résultat, en reps.");
        await total.FillAsync("130");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("130 reps");
        await Assertions.Expect(page.Locator("[data-parts] .tile-scheme")).ToHaveTextAsync(["1:00 · 24 kg", "1:00", "0:30", "0:30"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var part = Assert.IsType<EmomPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal((720, 130), (part.TotalSeconds, part.TotalReps));
        Assert.Equal([60, 60, 30, 30], part.Lines().Select(l => (int?)l[0].IntervalSeconds));
        Assert.All(part.Movements, m => Assert.Null(m.Reps));

        // The session form shows the durations, and moving a line takes its own with it.
        await page.Visit(new Uri(page.Url).AbsolutePath + "/edit");
        var lines = page.Locator("#partie-1 .mv-item");
        await Assertions.Expect(lines.Locator("[data-summary]")).ToHaveTextAsync(["1:00 · 24 kg", "1:00", "0:30", "0:30"]);
        await lines.Nth(1).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(1).Locator("[data-act=mv-up]").ClickAsync();
        await Assertions.Expect(page.Locator("#partie-1 [data-interval-line]").First).ToHaveValueAsync("0");
        await Assertions.Expect(lines.First).ToHaveAttributeAsync("data-name", "Row erg");
    }

    [Fact]
    public async Task A_buy_in_comes_before_a_movement_in_max_reps_and_the_score_is_a_number_of_reps()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterBuyIn(page);
        await Choose(page, "Burpee");
        await page.Locator("#st-goal-max").CheckAsync();
        await Assertions.Expect(page.Locator("#st-n")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-of=max]")).ToHaveTextAsync("Autant de reps que possible dans le temps qui reste après le buy-in.");
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "Ajouter");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un tour ?");
        await Assertions.Expect(page.Locator("[data-step=round] .mv-sum")).ToHaveTextAsync(["Max reps"]);
        await Assertions.Expect(page.Locator("[data-max-hint]")).ToBeVisibleAsync();
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);

        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("#st-p1-rounds")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#st-p1-in-rounds")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#st-p1-total-hint")).ToBeVisibleAsync();
        await page.Locator("#st-p1-total").FillAsync("87");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-parts] .tile-scheme")).ToHaveTextAsync(["Buy-in 15 cal", "Max reps"]);
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync("87 reps");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var (_, part) = await Saved(phone);
        Assert.Equal((0, 87, true, true), (part.Rounds, part.ExtraReps, part.HasBuyIn, part.IsMaxReps));
        Assert.Equal(["Row erg", "Burpee"], part.Movements.OrderBy(m => m.Position).Select(m => m.Movement!.Name));
    }

    [Fact]
    public async Task A_second_movement_asks_the_reps_of_the_one_in_max_reps_and_the_edit_form_keeps_the_buy_in_first()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await EnterBuyIn(page);
        await Choose(page, "Burpee");
        await page.Locator("#st-goal-max").CheckAsync();
        await Continue(page, "Ajouter");
        await Choose(page, "Pull-up");
        await Assertions.Expect(page.Locator("#st-goal-max")).ToBeHiddenAsync();
        await Continue(page, "Ajouter");
        await Continue(page);
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-round-err")).ToContainTextAsync("Indique les reps de Burpee.");
        await page.Locator("[data-step=round] [data-edit]").First.ClickAsync();
        await page.Locator("#st-n").FillAsync("12");
        await Continue(page, "Enregistrer");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);

        // The tiles are those of a round.
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-scores] .tile-name")).ToHaveTextAsync(["Burpee", "Pull-up"]);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#st-p1-lr1").FillAsync("7");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var (session, part) = await Saved(phone);
        Assert.Equal((5, 7), (part.Rounds, part.ExtraReps));
        Assert.Equal([0, 7, 0], part.LastRoundReps!);

        // Duplicated in the session form, a line of the buy-in stays in it, before the round.
        await page.Visit($"/sessions/{session.Id}/edit");
        await page.Locator("#partie-1 .mv-item .line-menu summary").First.ClickAsync();
        await page.Locator("#partie-1 .mv-item [data-act=mv-dup]").First.ClickAsync();
        await Assertions.Expect(page.Locator("#partie-1 [data-buy-in]")).ToHaveCountAsync(2);
        await page.Locator("#session-form button[type=submit]:visible").Last.ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        (_, part) = await Saved(phone);
        Assert.Equal([true, true, false, false], part.Movements.OrderBy(m => m.Position).Select(m => m.IsBuyIn));
        Assert.Equal((5, 7), (part.Rounds, part.ExtraReps));
    }

    // #747: a rest between two parts is one page, shown at its place, corrected, refused and kept by the session form.
    [Fact]
    public async Task A_rest_between_two_parts_is_a_duration_and_has_no_score()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await AddAmrap(page, 12, "Burpee");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await phone.AssertNoHorizontalScroll();
        await Tile(page, "Repos").ClickAsync();

        // The tiles and the wheel show one value, whichever was touched, within its bounds.
        await AssertStep(page, "Combien de repos ?");
        await Assertions.Expect(page.Locator("[data-step=rest] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 2 · Repos");
        await Assertions.Expect(page.Locator("#st-rest-120")).ToBeCheckedAsync();
        await phone.AssertNoHorizontalScroll();
        await page.Locator("#st-rest-30").CheckAsync();
        var minutes = page.Locator("[data-wheel=st-rest][data-part=min]");
        var seconds = page.Locator("[data-wheel=st-rest][data-part=sec]");
        await Assertions.Expect(seconds).ToHaveAttributeAsync("aria-valuenow", "30");
        await seconds.PressAsync("Home");
        await Assertions.Expect(seconds).ToHaveAttributeAsync("aria-valuenow", "5");
        await minutes.PressAsync("End");
        await Assertions.Expect(seconds).ToHaveAttributeAsync("aria-valuenow", "0");
        await page.Locator("#st-rest-90").CheckAsync();

        // #773: each unit scrolls on its half, up to the middle.
        var touch = await Touch.Start(page);
        var frame = page.Locator(".wheel", new() { Has = minutes });
        await Touch.Center(frame);
        var box = (await frame.BoundingBoxAsync())!;
        var middle = box.X + (box.Width / 2);
        await Touch.Swipe(touch, middle - 10, box.Y + 100, middle - 10, box.Y + 30);
        await Assertions.Expect(minutes).Not.ToHaveAttributeAsync("aria-valuenow", "1");
        await Assertions.Expect(seconds).ToHaveAttributeAsync("aria-valuenow", "30");
        await page.Locator("#st-rest-90").CheckAsync();
        await Touch.Swipe(touch, middle + 10, box.Y + 100, middle + 10, box.Y + 30);
        await Assertions.Expect(seconds).Not.ToHaveAttributeAsync("aria-valuenow", "30");
        await Assertions.Expect(minutes).ToHaveAttributeAsync("aria-valuenow", "1");
        await page.Locator("#st-rest-90").CheckAsync();
        await minutes.PressAsync("ArrowUp");
        await Assertions.Expect(page.Locator("#st-rest-150")).ToBeCheckedAsync();
        await Continue(page);

        // Listed with its duration and no movement; corrected, it comes back to the list.
        await AssertStep(page, "Une autre partie ?");
        var titles = page.Locator("[data-listed] .part-kind");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 12′", "Repos 2:30"]);
        await Assertions.Expect(page.Locator("[data-listed] > li").Nth(1).Locator(".part-tiles")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 20, "Row erg");
        await titles.Nth(1).ClickAsync();
        await AssertStep(page, "Combien de repos ?");
        await Assertions.Expect(page.Locator("#st-rest-150")).ToBeCheckedAsync();
        await page.Locator("#st-rest-180").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 12′", "Repos 3:00", "AMRAP 20′"]);
        await phone.AssertNoHorizontalScroll();
        await Continue(page);

        // Each AMRAP has its score, the rest none.
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-scores] > section > h2")).ToHaveTextAsync(["AMRAP 12′", "AMRAP 20′"]);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#st-p3-rounds").FillAsync("4");
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync(["AMRAP 12′", "Repos 3:00", "AMRAP 20′"]);
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync(["5t", "", "4t"]);
        await phone.AssertNoHorizontalScroll();

        // A duration the wheel cannot give, refused by the server, is said on its page.
        await page.Locator("[data-parts] a.stretched").Nth(1).ClickAsync();
        await page.Locator("#st-rest").EvaluateAsync("field => { field.value = '3600'; field.form.dispatchEvent(new Event('input')); field.closest('section').querySelector('[data-next]').click(); }");
        await AssertStep(page, "Ta séance");
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator("#st-rest-err")).ToHaveTextAsync("Le repos va de 0:05 à 30:00.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Combien de repos ?");
        await page.Locator("#st-rest-120").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal("AMRAP 12 5, rest 120, AMRAP 20 4", await Rests(phone));

        // At its place on the page and the card; the title leaves it out.
        await Assertions.Expect(page.Locator("main h1")).ToHaveTextAsync("AMRAP 12′ + AMRAP 20′");
        await Assertions.Expect(page.Locator("main .card .part-kind")).ToHaveTextAsync(["AMRAP 12′", "Repos 2:00", "AMRAP 20′"]);
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Link, new() { Name = "Modifier" }).ClickAsync();

        // The session form shows the duration and none of the fields of the other types.
        var rest = page.Locator("#partie-2");
        await Assertions.Expect(rest.Locator("#p2-rest")).ToHaveValueAsync("2:00");
        await Assertions.Expect(rest.Locator("input:not([type=radio]):visible, textarea:visible")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("#partie-1").GetByText("Repos", new() { Exact = true })).ToHaveCountAsync(0);
        await rest.ScrollIntoViewIfNeededAsync();
        await phone.AssertNoHorizontalScroll();
        await rest.Locator("#p2-rest").FillAsync("1:30");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal("AMRAP 12 5, rest 90, AMRAP 20 4", await Rests(phone));
        await page.Visit("/sessions");
        await Assertions.Expect(page.Locator("li.session-fold .part-kind")).ToHaveTextAsync(["AMRAP 12′", "Repos 1:30", "AMRAP 20′"]);
        await phone.AssertNoHorizontalScroll();
    }

    // #747: a session of rests only goes no further than the list; planned, the rest is counted down in the run.
    [Fact]
    public async Task A_rest_alone_is_refused_and_a_planned_one_is_counted_down_between_its_parts()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await Tile(page, "Repos").ClickAsync();
        await page.Locator("#st-rest-180").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("#st-parts-err")).ToHaveTextAsync("Ajoute une partie qui n’est pas un repos.");
        await phone.AssertNoHorizontalScroll();

        // Left there, it comes back.
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Une autre partie ?");
        var titles = page.Locator("[data-listed] .part-kind");
        await Assertions.Expect(titles).ToHaveTextAsync(["Repos 3:00"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 12, "Burpee");
        await page.Locator("[data-listed] > li").Nth(1).Locator("summary").ClickAsync();
        await page.Locator("[data-listed] > li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Monter" }).ClickAsync();
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 12′", "Repos 3:00"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 20, "Row erg");
        await Continue(page);
        await page.Locator("#date").FillAsync(TimeZoneInfo.ConvertTime(phone.App.Time.GetUtcNow().AddMinutes(2), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal("AMRAP 12 -, rest 180, AMRAP 20 -", await Rests(phone));

        // The run counts it down after the first part, and says what comes next.
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-phase")).ToHaveTextAsync("Récupère");
        await Assertions.Expect(page.Locator("#run-timer")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^(3:00|2:5[0-9])$"));
        await Assertions.Expect(page.Locator("#run-sets h2")).ToHaveTextAsync("Puis AMRAP B");
        await phone.AssertNoHorizontalScroll();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("AMRAP 20 min");
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminé", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Tours complets" }).Nth(0).FillAsync("6");
        await page.GetByRole(AriaRole.Textbox, new() { Name = "Tours complets" }).Nth(1).FillAsync("7");
        await page.Locator("#run-score").GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("main .score-hero")).ToContainTextAsync("6t");
        Assert.Equal("AMRAP 12 6, rest 180, AMRAP 20 7", await Rests(phone));
        await Assertions.Expect(page.Locator("main .card .part-kind")).ToHaveTextAsync(["AMRAP 12′", "Repos 3:00", "AMRAP 20′"]);
    }

    // From the home page, as an athlete does.
    internal static async Task OpenLibre(IPage page)
    {
        await page.Visit("/");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle séance" }).ClickAsync();
        await page.Locator("a.pick", new() { HasText = "WOD" }).ClickAsync();
        await page.Locator("a.pick", new() { HasText = "Libre" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions/new/steps");
    }

    // 5 × 5 snatches at 60 kg, 2 minutes of rest, then 12 minutes of burpees, up to the list of the parts.
    internal static async Task EnterForceRestAmrap(IPage page)
    {
        await Tile(page, "Force").ClickAsync();
        await Continue(page);
        await ChooseLift(page, "Snatch");
        await page.Locator("#st-load").FillAsync("60");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await Tile(page, "Repos").ClickAsync();
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 12, "Burpee");
    }

    internal static async Task AddText(IPage page, string text)
    {
        await Tile(page, "Texte libre").ClickAsync();
        await page.Locator("#st-text").FillAsync(text);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
    }

    // "AMRAP 12 5, rest 120": the minutes and the rounds of each AMRAP, the seconds of each rest.
    internal static async Task<string> Rests(Phone phone) => string.Join(", ", (await SavedSession(phone)).Parts.OrderBy(p => p.Position).Select(p => p switch
    {
        RestPart rest => $"rest {rest.RestSeconds}",
        AmrapPart amrap => $"AMRAP {amrap.DurationSeconds / 60} {amrap.Rounds?.ToString(CultureInfo.InvariantCulture) ?? "-"}",
        _ => p.GetType().Name,
    }));

    internal const string RenfoLines = "DB Row 12 22.5kg×2 b0 | Plank - 10kg 45s b0 | Push-up - 30s b1 | Row erg - 60s b1";

    // Each line, one set: its reps, its quantity and its block.
    internal static string RenfoOf(SessionPart part) => string.Join(" | ", part.Lines().Select(line =>
    {
        var set = Assert.Single(line);
        var quantities = string.Join(" ", set.OrderedQuantities().Select(q => $"{q.Value.ToString("0.##", CultureInfo.InvariantCulture)}{Quantity.Code(q.Unit)}{(q.Pair ? "×2" : "")}"));
        return $"{set.Movement!.Name} {(set.Reps is { } reps ? reps.ToString(CultureInfo.InvariantCulture) : "-")} {quantities} b{set.Block}";
    }));

    // A cap of 15 minutes, 3 rounds of deadlifts and box jumps, then 2 rounds of thrusters, on the step of the second block.
    internal static async Task EnterBlocks(IPage page)
    {
        await page.Visit(Address);
        await Tile(page, "For Time").ClickAsync();
        await AssertStep(page, "Quel time cap ?");
        await Assertions.Expect(page.GetByRole(AriaRole.Spinbutton, new() { Name = "Time cap : minutes" })).ToHaveAttributeAsync("aria-valuenow", "15");
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un round ?");
        await page.Locator("#st-rounds").FillAsync("2");
        await page.GetByRole(AriaRole.Button, new() { Name = "Un round de plus" }).ClickAsync();
        // Movements first, on « Continuer » as before another block.
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un autre bloc" }).ClickAsync();
        await Assertions.Expect(page.Locator("#st-round-err")).ToHaveTextAsync("Ajoute au moins un mouvement.");
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "Deadlift");
        await Continue(page, "Ajouter");
        await Choose(page, "Box jump");
        await page.Locator("#st-n").FillAsync("15");
        await page.Locator("[data-of=box] input[value='60']").CheckAsync();
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("#st-chosen-h")).ToHaveTextAsync("Dans le round");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("3");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter un autre bloc" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · For Time · Bloc 2");
        await page.Locator("#st-rounds").FillAsync("2");
        await page.Locator("[data-step=round] [data-add-move]").ClickAsync();
        await Choose(page, "Thruster");
        await page.Locator("#st-n").FillAsync("20");
        await page.Locator("#st-barbell").FillAsync("40");
        await Continue(page, "Ajouter");
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-step=round] [data-lines] .mv-sum")).ToHaveTextAsync(["20 reps · 40 kg"]);
    }

    internal static string BlocksOf(SessionPart part) =>
        string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => l[0].Movement!.Name))}"));

    // 12 minutes that start with 15 cal on the rower, up to the movements of the round.
    internal static async Task EnterBuyIn(IPage page)
    {
        await page.Visit(Address);
        await Tile(page, "AMRAP").ClickAsync();
        await page.Locator("#st-buy-in").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Quel buy\u2011in ?");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-buyIn-err")).ToBeVisibleAsync();
        await page.Locator("[data-step=buyIn] [data-add-move]").ClickAsync();
        await Choose(page, "Row erg");
        await Assertions.Expect(page.Locator("#st-goal-max")).ToBeHiddenAsync();
        await page.Locator("#st-n").FillAsync("15");
        await Continue(page, "Ajouter");
        await Assertions.Expect(page.Locator("#st-chosen-h")).ToHaveTextAsync("Dans le buy-in");
        await Continue(page);
        await AssertStep(page, "Quel buy\u2011in ?");
        await Continue(page);
        await AssertStep(page, "Quels mouvements ?");
    }

    // One round of 10 burpees, up to the date and the score.
    internal static async Task EnterRound(IPage page)
    {
        await page.Visit(Address);
        await Tile(page, "AMRAP").ClickAsync();
        await Continue(page);
        await Choose(page, "Burpee");
        await Continue(page, "Ajouter");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Continue(page);
        await AssertStep(page, "Date et score");
    }

    // A movement of an EMOM; its duration is a minute unless given.
    internal static async Task AddTimed(IPage page, string movement, int? seconds)
    {
        await Choose(page, movement);
        if (seconds is { } chosen)
        {
            await page.Locator($"[data-of=seconds] input[type=radio][value='{chosen.ToString(CultureInfo.InvariantCulture)}']").CheckAsync();
        }

        await Continue(page, "Ajouter");
    }

    // From the choice of a type: an AMRAP of these minutes with one movement, up to the list of the parts.
    internal static async Task AddAmrap(IPage page, int minutes, string movement)
    {
        await Tile(page, "AMRAP").ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        await page.Locator($"#st-dur-{minutes}").CheckAsync();
        await Continue(page);
        await Choose(page, movement);
        await Continue(page, "Ajouter");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
    }

    internal static async Task RemovePart(IPage page, int index)
    {
        var card = page.Locator("[data-listed] > li").Nth(index);
        await card.Locator("summary").ClickAsync();
        await card.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
    }

    internal static async Task Choose(IPage page, string movement)
    {
        await page.Locator("#st-q").FillAsync(movement);
        await page.Locator($"[data-group] a.pick[data-name='{movement}']").ClickAsync();
        await AssertStep(page, movement);
    }

    // A lift of a Force part: its sets are asked at once.
    internal static async Task ChooseLift(IPage page, string lift)
    {
        await page.Locator("#st-q").FillAsync(lift);
        await page.Locator($"[data-group] a.pick[data-name='{lift}']").ClickAsync();
        await AssertStep(page, "Quelles séries ?");
    }

    internal static ILocator Tile(IPage page, string name) => page.Locator("a.pick:visible", new() { HasText = name });

    // 500 minutes, which the wheel cannot give, and « Continuer » at once: the wheel, still settling, would put its own value back.
    internal static Task ForgeDuration(IPage page) =>
        page.Locator("#st-duration").EvaluateAsync("field => { field.value = '500'; field.form.dispatchEvent(new Event('input')); field.closest('section').querySelector('[data-next]').click(); }");

    internal static Task Continue(IPage page, string name = "Continuer") =>
        page.Locator("#steps-form").GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();

    internal static Task AssertStep(IPage page, string title) =>
        Assertions.Expect(page.Locator("#steps-form h1:visible")).ToHaveTextAsync(title, new() { UseInnerText = true });

    internal static string InDays(Phone phone, int days) =>
        TimeZoneInfo.ConvertTime(phone.App.Time.GetUtcNow().AddDays(days), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    internal static async Task<(Session Session, AmrapPart Part)> Saved(Phone phone)
    {
        var session = await SavedSession(phone);
        return (session, Assert.IsType<AmrapPart>(Assert.Single(session.Parts)));
    }

    internal static async Task<Session> SavedSession(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters()
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .SingleAsync(TestContext.Current.CancellationToken);
    }
}
