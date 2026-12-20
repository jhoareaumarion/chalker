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
    private const string Address = "/sessions/new/steps";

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

    // #742: another part, asked its type again, listed with the others that can be corrected, moved and removed.
    [Fact]
    public async Task Another_part_is_added_corrected_moved_and_removed_and_each_part_has_its_score()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await AddAmrap(page, 12, "Burpee");
        var titles = page.Locator("[data-listed] .part-kind");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 12′"]);

        // The next part asks its type again; the back arrow of that step leads to the list.
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AssertStep(page, "Et ensuite ?");
        await Assertions.Expect(page.Locator("[data-step=type] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 2");
        await page.GoBackAsync();
        await AssertStep(page, "Une autre partie ?");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 20, "Row erg");
        await Assertions.Expect(page.Locator("[data-step=parts] .eyebrow")).ToHaveTextAsync("WOD libre · 2 parties");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 12′", "AMRAP 20′"]);
        await Assertions.Expect(page.Locator("[data-listed] > li").Nth(1).Locator(".tile-name")).ToHaveTextAsync(["Row erg"]);
        await phone.AssertNoHorizontalScroll();

        // The first part cannot go up, the last cannot go down; the second goes up.
        var first = page.Locator("[data-listed] > li").Nth(0);
        await first.Locator("summary").ClickAsync();
        await Assertions.Expect(first.GetByRole(AriaRole.Button, new() { Name = "Monter" })).ToBeDisabledAsync();
        await first.Locator("summary").ClickAsync();
        await page.Locator("[data-listed] > li").Nth(1).Locator("summary").ClickAsync();
        await Assertions.Expect(page.Locator("[data-listed] > li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Descendre" })).ToBeDisabledAsync();
        await page.Locator("[data-listed] > li").Nth(1).GetByRole(AriaRole.Button, new() { Name = "Monter" }).ClickAsync();
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 20′", "AMRAP 12′"]);

        // A part corrected from the list comes back to it.
        await titles.Nth(0).ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        await page.Locator("#st-dur-15").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Que fait-on dans un tour ?");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 15′", "AMRAP 12′"]);

        // A part removed leaves the other one.
        await RemovePart(page, 1);
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 15′"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 12, "Burpee");
        await Assertions.Expect(titles).ToHaveTextAsync(["AMRAP 15′", "AMRAP 12′"]);
        await Continue(page);

        // One score for each part, which names it.
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-step=end] .eyebrow")).ToHaveTextAsync("WOD libre · 2 parties");
        await Assertions.Expect(page.Locator("[data-scores] > section > h2")).ToHaveTextAsync(["AMRAP 15′", "AMRAP 12′"]);
        await page.Locator("#st-p1-rounds").FillAsync("3");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p2-rounds-err")).ToHaveTextAsync("Indique au moins un tour complet ou une rep.");
        await page.Locator("#st-p2-rounds").FillAsync("5");
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] a.stretched")).ToHaveTextAsync(["AMRAP 15′", "AMRAP 12′"]);
        await Assertions.Expect(page.Locator("[data-parts] strong")).ToHaveTextAsync(["3t", "5t"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var parts = (await SavedSession(phone)).Parts.OrderBy(p => p.Position).Cast<AmrapPart>().ToList();
        Assert.Equal([(900, 3, "Row erg"), (720, 5, "Burpee")], parts.Select(p => (p.DurationSeconds, p.Rounds ?? -1, p.Movements.Single().Movement!.Name)));
    }

    [Fact]
    public async Task A_session_holds_ten_parts_and_with_none_left_the_type_is_asked_again()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        var add = page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" });
        for (var i = 0; i < SessionInput.MaxParts; i++)
        {
            if (i > 0)
            {
                await add.ClickAsync();
            }

            await AddAmrap(page, 12, "Burpee");
        }

        await Assertions.Expect(page.Locator("[data-listed] > li")).ToHaveCountAsync(SessionInput.MaxParts);
        await Assertions.Expect(add).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await RemovePart(page, 4);
        await Assertions.Expect(add).ToBeVisibleAsync();

        while (await page.Locator("[data-listed] > li").CountAsync() > 1)
        {
            await RemovePart(page, 0);
        }

        // The last one goes too: back to the choice of a type, as for a first part, and the steps behind are harmless.
        await RemovePart(page, 0);
        await AssertStep(page, "Par quoi ça commence ?");
        await page.GoBackAsync();
        await AssertStep(page, "Par quoi ça commence ?");
        await Tile(page, "AMRAP").ClickAsync();
        await AssertStep(page, "Quelle durée ?");
    }

    [Fact]
    public async Task Left_on_the_list_every_part_comes_back_and_a_refused_post_says_the_part_that_is_wrong()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await AddAmrap(page, 12, "Burpee");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AddAmrap(page, 20, "Row erg");

        // Through another page: the same address again is a reload, which goes on without saying so.
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["AMRAP 12′", "AMRAP 20′"]);
        await Continue(page);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await page.Locator("#st-p2-rounds").FillAsync("4");
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");

        // A value the wheel cannot give, in the second part.
        await page.Locator("[data-parts] a.stretched").Nth(1).ClickAsync();
        await ForgeDuration(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await Assertions.Expect(page.Locator("#st-duration-err")).ToHaveTextAsync("La durée va de 1 à 120 min.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Quelle durée ?");
        await Assertions.Expect(page.Locator("[data-step=time] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 2 · AMRAP");
        await page.Locator("#st-dur-20").CheckAsync();
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["AMRAP 12′", "AMRAP 20′"]);
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p2-rounds")).ToHaveValueAsync("4");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var parts = (await SavedSession(phone)).Parts.OrderBy(p => p.Position).Cast<AmrapPart>().ToList();
        Assert.Equal([(720, 5), (1200, 4)], parts.Select(p => (p.DurationSeconds, p.Rounds ?? -1)));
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

    // #748: « Libre » opens the steps. A Force part, a rest and an AMRAP, each on its pages, saved as done.
    [Fact]
    public async Task Libre_opens_the_steps_and_a_force_part_a_rest_and_an_amrap_are_saved_as_done()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await OpenLibre(page);
        await AssertStep(page, "Par quoi ça commence ?");
        await Assertions.Expect(page.Locator("[data-long-draft]")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        // Nothing entered: the arrow and the back button leave as they do elsewhere.
        await page.Locator("#steps-form [data-back]:visible").ClickAsync();
        await page.WaitForURLAsync("**/sessions/choose/wod");
        await page.GetByRole(AriaRole.Link, new() { Name = "Libre" }).ClickAsync();
        await AssertStep(page, "Par quoi ça commence ?");

        await EnterForceRestAmrap(page);
        await phone.AssertNoHorizontalScroll();
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["Force 15′", "Repos 2:00", "AMRAP 12′"]);
        // The arrow goes back one step at a time, and nothing is lost.
        await page.Locator("#steps-form [data-back]:visible").ClickAsync();
        await AssertStep(page, "Que fait-on dans un tour ?");
        await page.Locator("#steps-form [data-back]:visible").ClickAsync();
        await AssertStep(page, "Quels mouvements ?");
        await page.GoForwardAsync();
        await page.GoForwardAsync();
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveCountAsync(3);
        await Continue(page);
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-scores] > section")).ToHaveCountAsync(1);
        await page.Locator("#st-p3-rounds").FillAsync("6");
        await Continue(page);
        await page.Locator("#rpe-7").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-rest-hint]")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var session = await SavedSession(phone);
        Assert.False(session.IsPlanned);
        Assert.Equal("StrengthPart, rest 120, AMRAP 12 6", await Rests(phone));
    }

    // #748: the same with a date to come is a plan, which is then done; a rest that opens it is said not to be counted down.
    [Fact]
    public async Task Libre_with_a_date_to_come_is_planned_then_run()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await OpenLibre(page);
        await EnterForceRestAmrap(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await Tile(page, "Repos").ClickAsync();
        await Continue(page);
        await Continue(page);
        await page.Locator("#date").FillAsync(TimeZoneInfo.ConvertTime(phone.App.Time.GetUtcNow().AddMinutes(2), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-rest-hint]")).ToHaveTextAsync("« Faire la séance » passe un repos placé au début ou à la fin.");
        await phone.AssertNoHorizontalScroll();
        // Taken away, there is nothing left to say.
        await page.GoBackAsync();
        await page.GoBackAsync();
        await AssertStep(page, "Une autre partie ?");
        await RemovePart(page, 3);
        await Continue(page);
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-rest-hint]")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.True((await SavedSession(phone)).IsPlanned);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("Snatch");
    }

    // #748: what was left in the session form, which « Libre » opened before, is said and opened from the first step.
    [Fact]
    public async Task An_entry_left_in_the_session_form_is_still_reached_from_libre_without_a_network_too()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await page.Visit("/sessions/new");
        await page.Locator("#partie-1").GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Course en forêt");
        await phone.CutNetwork();

        await OpenLibre(page);
        var left = page.Locator("[data-long-draft]");
        await Assertions.Expect(left).ToContainTextAsync("Une saisie non enregistrée t’attend dans le formulaire complet.");
        await phone.AssertNoHorizontalScroll();
        // An entry begun in the steps leaves the other alone.
        await AddText(page, "Mobilité");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await AssertStep(page, "Et ensuite ?");
        await Assertions.Expect(left).ToBeHiddenAsync();
        await page.GoBackAsync();
        await RemovePart(page, 0);
        await AssertStep(page, "Par quoi ça commence ?");
        await left.GetByRole(AriaRole.Link, new() { Name = "La reprendre" }).ClickAsync();

        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#p1-desc")).ToHaveValueAsync("Course en forêt");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await OpenLibre(page);
        await AssertStep(page, "Par quoi ça commence ?");
        await Assertions.Expect(left).ToBeHiddenAsync();
        await phone.RestoreNetwork();
    }

    // #748: « Texte libre », the part in the athlete's words: one page, no score; left, queued and sent, it stays as written.
    [Fact]
    public async Task A_text_is_a_part_alone_taken_up_again_and_sent_once_the_network_is_back()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await OpenLibre(page);
        await Tile(page, "Texte libre").ClickAsync();
        await AssertStep(page, "Décris ta partie");
        await Assertions.Expect(page.Locator("[data-step=text] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 1 · Texte libre");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-text-err")).ToHaveTextAsync("Décris ta partie en quelques mots.");
        await page.Locator("#st-text").FillAsync("Mobilité hanches\nCourse");
        await phone.AssertNoHorizontalScroll();

        // Left on its page, it comes back; Enter writes a line.
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertStep(page, "Décris ta partie");
        await Assertions.Expect(page.Locator("#st-text")).ToHaveValueAsync("Mobilité hanches\nCourse");
        await page.Locator("#st-text").PressAsync("Control+End");
        await page.Locator("#st-text").PressAsync("Enter");
        await AssertStep(page, "Décris ta partie");
        await page.Locator("#st-text").PressSequentiallyAsync("Gainage");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["Texte libre"]);
        await Assertions.Expect(page.Locator("[data-listed] .movement-lines li")).ToHaveTextAsync(["Mobilité hanches", "Course", "Gainage"]);
        await Continue(page);
        await AssertStep(page, "Quelle date ?");
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await AssertStep(page, "Ta séance");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        var waiting = page.Locator("[data-outbox-pending=session] li");
        await Assertions.Expect(waiting).ToContainTextAsync("Texte libre");
        await waiting.Locator("a").ClickAsync();
        await AssertStep(page, "Ta séance");
        await page.Locator("[data-parts] a.stretched").ClickAsync();
        await AssertStep(page, "Décris ta partie");
        await page.Locator("#st-text").FillAsync("Course\nGainage");
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        // The clock of the server stands still, the phone's does not: the session must not be to come for the server.
        phone.App.Time.Advance(TimeSpan.FromMinutes(5));
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        Assert.Equal("Course\nGainage", Assert.IsType<FreeFormPart>(Assert.Single((await SavedSession(phone)).Parts)).Description);
    }

    [Fact]
    public async Task A_text_the_server_refuses_is_said_on_its_page_with_the_text_still_there()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit(Address);
        await AddAmrap(page, 12, "Burpee");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        // Longer than the field takes: typed, it stops at 2000.
        await Tile(page, "Texte libre").ClickAsync();
        await page.Locator("#st-text").EvaluateAsync("field => { field.value = 'x'.repeat(2001); field.dispatchEvent(new Event('input', { bubbles: true })); }");
        await Continue(page);
        await Continue(page);
        await page.Locator("#st-p1-rounds").FillAsync("5");
        await Continue(page);
        await Continue(page);
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator("#st-text-err")).ToHaveTextAsync("La description fait 2000 caractères au plus.");
        phone.ExpectErrors = false;
        await AssertStep(page, "Décris ta partie");
        Assert.Equal(2001, (await page.Locator("#st-text").InputValueAsync()).Length);
        await page.Locator("#st-text").FillAsync("Retour au calme");
        await Continue(page);
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-rounds")).ToHaveValueAsync("5");
        await Continue(page);
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var parts = (await SavedSession(phone)).Parts.OrderBy(p => p.Position).ToList();
        Assert.Equal((5, "Retour au calme"), (((AmrapPart)parts[0]).Rounds, parts[1].Description));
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


    // From the home page, as an athlete does.
    private static async Task OpenLibre(IPage page)
    {
        await page.Visit("/");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle séance" }).ClickAsync();
        await page.Locator("a.pick", new() { HasText = "WOD" }).ClickAsync();
        await page.Locator("a.pick", new() { HasText = "Libre" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions/new/steps");
    }

    // 5 × 5 snatches at 60 kg, 2 minutes of rest, then 12 minutes of burpees, up to the list of the parts.
    private static async Task EnterForceRestAmrap(IPage page)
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

    private static async Task AddText(IPage page, string text)
    {
        await Tile(page, "Texte libre").ClickAsync();
        await page.Locator("#st-text").FillAsync(text);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
    }

    // "AMRAP 12 5, rest 120": the minutes and the rounds of each AMRAP, the seconds of each rest.
    private static async Task<string> Rests(Phone phone) => string.Join(", ", (await SavedSession(phone)).Parts.OrderBy(p => p.Position).Select(p => p switch
    {
        RestPart rest => $"rest {rest.RestSeconds}",
        AmrapPart amrap => $"AMRAP {amrap.DurationSeconds / 60} {amrap.Rounds?.ToString(CultureInfo.InvariantCulture) ?? "-"}",
        _ => p.GetType().Name,
    }));

    private const string RenfoLines = "DB Row 12 22.5kg×2 b0 | Plank - 10kg 45s b0 | Push-up - 30s b1 | Row erg - 60s b1";

    // Each line, one set: its reps, its quantity and its block.
    private static string RenfoOf(SessionPart part) => string.Join(" | ", part.Lines().Select(line =>
    {
        var set = Assert.Single(line);
        var quantities = string.Join(" ", set.OrderedQuantities().Select(q => $"{q.Value.ToString("0.##", CultureInfo.InvariantCulture)}{Quantity.Code(q.Unit)}{(q.Pair ? "×2" : "")}"));
        return $"{set.Movement!.Name} {(set.Reps is { } reps ? reps.ToString(CultureInfo.InvariantCulture) : "-")} {quantities} b{set.Block}";
    }));

    // A cap of 15 minutes, 3 rounds of deadlifts and box jumps, then 2 rounds of thrusters, on the step of the second block.
    private static async Task EnterBlocks(IPage page)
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

    private static string BlocksOf(SessionPart part) =>
        string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => l[0].Movement!.Name))}"));

    // 12 minutes that start with 15 cal on the rower, up to the movements of the round.
    private static async Task EnterBuyIn(IPage page)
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
    private static async Task EnterRound(IPage page)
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
    private static async Task AddTimed(IPage page, string movement, int? seconds)
    {
        await Choose(page, movement);
        if (seconds is { } chosen)
        {
            await page.Locator($"[data-of=seconds] input[type=radio][value='{chosen.ToString(CultureInfo.InvariantCulture)}']").CheckAsync();
        }

        await Continue(page, "Ajouter");
    }

    // From the choice of a type: an AMRAP of these minutes with one movement, up to the list of the parts.
    private static async Task AddAmrap(IPage page, int minutes, string movement)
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

    private static async Task RemovePart(IPage page, int index)
    {
        var card = page.Locator("[data-listed] > li").Nth(index);
        await card.Locator("summary").ClickAsync();
        await card.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
    }

    private static async Task Choose(IPage page, string movement)
    {
        await page.Locator("#st-q").FillAsync(movement);
        await page.Locator($"[data-group] a.pick[data-name='{movement}']").ClickAsync();
        await AssertStep(page, movement);
    }

    // A lift of a Force part: its sets are asked at once.
    private static async Task ChooseLift(IPage page, string lift)
    {
        await page.Locator("#st-q").FillAsync(lift);
        await page.Locator($"[data-group] a.pick[data-name='{lift}']").ClickAsync();
        await AssertStep(page, "Quelles séries ?");
    }

    private static ILocator Tile(IPage page, string name) => page.Locator("a.pick:visible", new() { HasText = name });

    // 500 minutes, which the wheel cannot give, and « Continuer » at once: the wheel, still settling, would put its own value back.
    private static Task ForgeDuration(IPage page) =>
        page.Locator("#st-duration").EvaluateAsync("field => { field.value = '500'; field.form.dispatchEvent(new Event('input')); field.closest('section').querySelector('[data-next]').click(); }");

    private static Task Continue(IPage page, string name = "Continuer") =>
        page.Locator("#steps-form").GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();

    private static Task AssertStep(IPage page, string title) =>
        Assertions.Expect(page.Locator("#steps-form h1:visible")).ToHaveTextAsync(title, new() { UseInnerText = true });

    private static string InDays(Phone phone, int days) =>
        TimeZoneInfo.ConvertTime(phone.App.Time.GetUtcNow().AddDays(days), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static async Task<(Session Session, AmrapPart Part)> Saved(Phone phone)
    {
        var session = await SavedSession(phone);
        return (session, Assert.IsType<AmrapPart>(Assert.Single(session.Parts)));
    }

    private static async Task<Session> SavedSession(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters()
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .SingleAsync(TestContext.Current.CancellationToken);
    }
}
