using System.Globalization;
using Chalker.Web.Pages.Sessions;
using Chalker.Domain;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;
using static Chalker.E2E.Tests.StepsTests;

namespace Chalker.E2E.Tests;

// ADR 0053: a session of several parts (#742), « Libre » and « Texte libre » (#748).
public sealed class StepsSessionTests(PostgresServer postgres)
{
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

    // #744, #745, #748: without a network, a part left on its step comes back there, whatever its kind; the three wait
    // together, are corrected while they wait, and are sent as entered.
    [Fact]
    public async Task A_force_part_a_for_time_and_a_text_left_halfway_come_back_and_are_sent_once_the_network_is_back()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await OpenLibre(page);
        await Tile(page, "Force").ClickAsync();
        await Continue(page);
        await ChooseLift(page, "Snatch");
        await page.Locator("#st-load").FillAsync("60");
        await Continue(page);
        await AssertStep(page, "Snatch");
        await LeaveAndComeBack(page);
        await AssertStep(page, "Snatch");
        await Assertions.Expect(page.Locator("[data-sets] .row-title")).ToHaveTextAsync(["5 × 5 à 75 %"]);
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await EnterBlocks(page, part: 2);
        await LeaveAndComeBack(page);
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 2 · For Time · Bloc 2");
        await Assertions.Expect(page.Locator("#st-rounds")).ToHaveValueAsync("2");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une partie" }).ClickAsync();
        await Tile(page, "Texte libre").ClickAsync();
        await AssertStep(page, "Décris ta partie");
        await Assertions.Expect(page.Locator("[data-step=text] .eyebrow")).ToHaveTextAsync("WOD libre · Partie 3 · Texte libre");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-text-err")).ToHaveTextAsync("Décris ta partie en quelques mots.");
        await page.Locator("#st-text").FillAsync("Mobilité hanches\nCourse");
        await phone.AssertNoHorizontalScroll();
        await LeaveAndComeBack(page);
        await AssertStep(page, "Décris ta partie");
        await Assertions.Expect(page.Locator("#st-text")).ToHaveValueAsync("Mobilité hanches\nCourse");
        // Enter writes a line.
        await page.Locator("#st-text").PressAsync("Control+End");
        await page.Locator("#st-text").PressAsync("Enter");
        await AssertStep(page, "Décris ta partie");
        await page.Locator("#st-text").PressSequentiallyAsync("Gainage");
        await Continue(page);
        await AssertStep(page, "Une autre partie ?");
        await Assertions.Expect(page.Locator("[data-listed] .part-kind")).ToHaveTextAsync(["Force 15′", "For Time · cap 15′", "Texte libre"]);
        await Assertions.Expect(page.Locator("[data-listed] > li").Last.Locator(".movement-lines li")).ToHaveTextAsync(["Mobilité hanches", "Course", "Gainage"]);

        await Continue(page);
        await page.Locator("#st-p2-time").FillAsync("1342");
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer" }).ClickAsync();
        await AssertStep(page, "Ta séance");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");

        var waiting = page.Locator("[data-outbox-pending=session] li");
        await Assertions.Expect(waiting).ToContainTextAsync("Force");
        await Assertions.Expect(waiting).ToContainTextAsync("Texte libre");
        await waiting.Locator("a").ClickAsync();
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-parts] strong", new() { HasText = "13:42" })).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("[data-parts] .tile-name", new() { HasText = "Thruster" })).ToHaveCountAsync(1);
        await page.Locator("[data-parts] a.stretched").Last.ClickAsync();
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
        var parts = (await SavedSession(phone)).Parts.OrderBy(p => p.Position).ToList();
        Assert.Equal(3, parts.Count);
        Assert.Equal([(60m, (short?)75)], Assert.IsType<StrengthPart>(parts[0]).Sets.Select(s => (s.LoadKg, s.PrescribedPercent)).Distinct());
        Assert.Equal((822, "3: Deadlift, Box jump | 2: Thruster"), (Assert.IsType<ForTimePart>(parts[1]).TimeSeconds, BlocksOf(parts[1])));
        Assert.Equal("Course\nGainage", Assert.IsType<FreeFormPart>(parts[2]).Description);
    }

    // Through another page: the same address again is a reload, which goes on without saying so.
    private static async Task LeaveAndComeBack(IPage page)
    {
        await page.Visit("/sessions");
        await page.Visit(Address);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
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
}
