using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static Chalker.E2E.Tests.StepsTests;

namespace Chalker.E2E.Tests;

// #767, ADR 0054: a saved session is corrected in the pages of « WOD libre », which come back to it.
public sealed class CorrectSessionTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_session_is_corrected_part_by_part_and_saved_once()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await SaveAmrap(page);
        var before = await Words(phone);

        // Opened from the top of its page and saved as it is: nothing changes.
        await Edit(page);
        await Assertions.Expect(page.Locator("[data-band]")).ToContainTextAsync("Modification en cours");
        await Assertions.Expect(page.Locator("[data-cards] .part-kind")).ToHaveTextAsync(["AMRAP 12′"]);
        await Assertions.Expect(page.Locator("[data-cards] .line-body")).ToHaveTextAsync(["15 Wall ball – 9 kg", "10 Burpee"]);
        await Assertions.Expect(page.Locator("[data-band-scores]")).ToContainTextAsync("5t + 4");
        await phone.AssertNoHorizontalScroll();
        await Save(page);
        Assert.Equal(before, await Words(phone));

        // A figure: « OK » comes back to the part, then to the session.
        await Edit(page);
        await page.Locator("[data-open-part]").ClickAsync();
        await AssertStep(page, "AMRAP");
        await Assertions.Expect(page.Locator("[data-time-said]")).ToHaveTextAsync("12 min");
        await phone.AssertNoHorizontalScroll();
        await page.Locator("[data-rows] [data-open-line]").First.ClickAsync();
        await AssertStep(page, "Wall ball");
        await page.Locator("#st-n").FillAsync("20");
        await Continue(page, "OK");
        await AssertStep(page, "AMRAP");
        await Assertions.Expect(page.Locator("[data-rows] .mv-sum").First).ToHaveTextAsync("20 reps · 9 kg");

        // A movement added shows in the list at once, and is moved there.
        await page.Locator("[data-new-line]").ClickAsync();
        await Choose(page, "Pull-up");
        await Continue(page, "OK");
        await AssertStep(page, "AMRAP");
        await Assertions.Expect(page.Locator("[data-rows] .row-title")).ToHaveTextAsync(["Wall ball", "Burpee", "Pull-up"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Monter Pull-up" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer Burpee" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-rows] .row-title")).ToHaveTextAsync(["Wall ball", "Pull-up"]);
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-step=edit] h1")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-cards] .tag-modified")).ToHaveCountAsync(1);

        // A rest added, then moved before.
        await page.Locator("[data-new-part]").ClickAsync();
        await Tile(page, "Repos").ClickAsync();
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-cards] .part-kind")).ToHaveTextAsync(["AMRAP 12′", "Repos 2:00"]);
        await page.Locator("[data-cards] summary").First.ClickAsync();
        await page.Locator("[data-cards] summary").Last.ClickAsync();
        await Assertions.Expect(page.Locator("[data-cards] details[open]")).ToHaveCountAsync(1);
        await page.Locator("[data-cards] details[open]").GetByRole(AriaRole.Button, new() { Name = "Monter" }).ClickAsync();

        // The score and the effort, on one page.
        await page.Locator("[data-results]").ClickAsync();
        await AssertStep(page, "Date, scores, RPE et durée");
        await page.Locator("#st-p2-rounds").FillAsync("6");
        await page.Locator("#rpe-8").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        // #906: the duration, on a page of its own with the wheel; typed, it goes with the one save.
        await Assertions.Expect(page.Locator("[data-duration-card]")).ToContainTextAsync("Pas de durée");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter la durée" }).ClickAsync();
        await AssertStep(page, "Durée de la séance");
        await Assertions.Expect(page.Locator("[data-wheel=edit-duration-field]")).ToHaveAttributeAsync("aria-valuetext", "60 min");
        await phone.AssertNoHorizontalScroll();
        await page.Locator("#edit-duration-45").CheckAsync();
        await Assertions.Expect(page.Locator("[data-wheel=edit-duration-field]")).ToHaveAttributeAsync("aria-valuetext", "45 min");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la durée" }).ClickAsync();
        await AssertStep(page, "Date, scores, RPE et durée");
        await Assertions.Expect(page.Locator("[data-duration-card]")).ToContainTextAsync("45 min · durée saisie");
        await Assertions.Expect(page.Locator("#rpe-8")).ToBeCheckedAsync();
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-band-scores]")).ToContainTextAsync("RPE 8");
        await page.Locator("#notes").FillAsync("Relu");
        await Save(page);

        Assert.Equal("rest 120 | AMRAP 720: Wall ball 20, Pull-up 10 = 6 + 4 | 8 Relu", await Words(phone));
        var typed = await SavedSession(phone);
        Assert.Equal((2700, DurationSource.Typed), (typed.DurationSeconds, typed.DurationSource));
    }

    [Fact]
    public async Task A_correction_left_is_taken_up_again_and_dropped_only_after_asking()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await SaveAmrap(page);
        var session = page.Url;
        // The draft of a new session is another one.
        await page.Visit(Address);
        await Tile(page, "Texte libre").ClickAsync();
        await page.Locator("#st-text").FillAsync("Brouillon");
        await Continue(page);
        await page.Visit(session);
        var asked = 0;
        var answer = false;
        page.Dialog += async (_, dialog) =>
        {
            asked++;
            await (answer ? dialog.AcceptAsync() : dialog.DismissAsync());
        };

        // Nothing changed: nothing is asked, nothing is kept.
        await Edit(page);
        await page.Locator("[data-band] [data-leave]").ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal(0, asked);
        await Edit(page);
        await Assertions.Expect(page.Locator("[data-draft-notice]")).ToHaveCountAsync(0);
        await page.Locator("[data-open-part]").ClickAsync();
        await page.Locator("[data-time] a").ClickAsync();
        await page.Locator("#st-dur-20").CheckAsync();
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-time-said]")).ToHaveTextAsync("20 min");

        // The app closed in the middle.
        await page.Visit(session);
        await Edit(page);
        await Assertions.Expect(page.Locator("[data-draft-notice]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-cards] .part-kind")).ToHaveTextAsync(["AMRAP 20′"]);
        await page.Locator("[data-band] [data-leave]").ClickAsync();
        await Assertions.Expect(page.Locator("[data-cards] .part-kind")).ToHaveTextAsync(["AMRAP 20′"]);
        answer = true;
        await page.Locator("[data-step=edit] .back-title [data-leave]").ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        Assert.Equal(2, asked);
        await Edit(page);
        await Assertions.Expect(page.Locator("[data-cards] .part-kind")).ToHaveTextAsync(["AMRAP 12′"]);

        await page.Visit(Address);
        await Assertions.Expect(page.Locator("[data-listed]")).ToContainTextAsync("Texte libre");
    }

    [Fact]
    public async Task What_is_wrong_is_said_on_the_page_that_holds_it()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await SaveAmrap(page);
        await Edit(page);
        await page.Locator("[data-open-part]").ClickAsync();

        // 500 minutes, which only the server refuses.
        await page.Locator("[data-time] a").ClickAsync();
        await AssertStep(page, "Quelle durée ?");
        // The wheel settles 120 ms after the scroll that drew it: the value typed meanwhile is not its to put back (#932).
        await page.Locator("#st-duration").EvaluateAsync("async field => { field.value = '500'; field.form.dispatchEvent(new Event('input')); await new Promise((done) => setTimeout(done, 300)); }");
        await Assertions.Expect(page.Locator("#st-duration")).ToHaveValueAsync("500");
        await page.Locator("[data-step=time] [data-next]").ClickAsync();
        await AssertStep(page, "AMRAP");
        await Continue(page, "OK");
        phone.ExpectErrors = true;
        await page.Locator("[data-save-session]").ClickAsync();
        await Assertions.Expect(page.Locator("#st-duration-err")).ToHaveTextAsync("La durée va de 1 à 120 min.");
        phone.ExpectErrors = false;
        await page.Locator("#st-dur-12").CheckAsync();
        await Continue(page, "OK");
        await AssertStep(page, "AMRAP");

        // A round made shorter than the reps of the last one: the score has to follow.
        await page.Locator("[data-rows] [data-open-line]").First.ClickAsync();
        await page.Locator("#st-n").FillAsync("3");
        await Continue(page, "OK");
        await Continue(page, "OK");
        await page.Locator("[data-save-session]").ClickAsync();
        await AssertStep(page, "Date, scores, RPE et durée");
        await Assertions.Expect(page.Locator("#st-p1-tiles-err")).ToBeVisibleAsync();

        // Nothing left to save.
        await page.Locator("[data-step=end] [data-back]").ClickAsync();
        await page.Locator("[data-cards] summary").ClickAsync();
        await page.Locator("[data-cards]").GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
        await page.Locator("[data-save-session]").ClickAsync();
        await Assertions.Expect(page.Locator("#st-parts-err")).ToHaveTextAsync("Une séance a de 1 à 10 parties.");
    }

    // #768
    [Fact]
    public async Task A_plan_whose_day_has_come_is_validated_in_two_pages()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await SaveAmrap(page);
        // Made a plan of yesterday, which no page can do.
        using (var scope = phone.App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            await db.Database.ExecuteSqlAsync($"update sessions set is_planned = true, performed_on = performed_on - 1", TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlAsync($"update session_parts set rounds = null, extra_reps = null, last_round_reps = null", TestContext.Current.CancellationToken);
        }

        await page.ReloadAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Valider", Exact = true }).ClickAsync();
        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-band]")).ToBeHiddenAsync();

        // Its parts can be corrected first.
        await page.Locator("[data-to-parts]").ClickAsync();
        await page.Locator("[data-open-part]").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer Burpee" }).ClickAsync();
        await Continue(page, "OK");
        await Continue(page);
        await AssertStep(page, "Date et score");
        await Continue(page);
        await Assertions.Expect(page.Locator("#st-p1-rounds-err")).ToBeVisibleAsync();
        await page.Locator("#st-p1-rounds").FillAsync("7");

        // A date to come only moves the plan.
        var date = await page.Locator("#date").InputValueAsync();
        await page.Locator("#date").FillAsync(InDays(phone, 1));
        await Assertions.Expect(page.Locator("[data-scores]")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-step=end] [data-next]")).ToHaveTextAsync("Enregistrer");
        await page.Locator("#date").FillAsync(date);
        await Continue(page);
        await AssertStep(page, "Comment était ta séance, dans son ensemble ?");
        await page.Locator("#rpe-8").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Save(page);

        Assert.Equal("AMRAP 720: Wall ball 15 = 7 + 0 | 8 ", await Words(phone));
        Assert.False((await SavedSession(phone)).IsPlanned);
    }

    // #769
    [Fact]
    public async Task The_sets_of_a_renfo_are_corrected_one_by_one_and_its_rest_follows()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        // Two sets and a rest, which « WOD libre » does not create.
        string press, rest;
        using (var scope = phone.App.Services.CreateScope())
        {
            var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
            press = (await movements.SingleAsync(m => m.Name == "Bench press", TestContext.Current.CancellationToken)).Id.ToString();
            rest = (await movements.SingleAsync(m => m.Name == "Rest", TestContext.Current.CancellationToken)).Id.ToString();
        }

        await SavePart(page, $"Type=accessory;Movements[0]={press};Movements[1]={rest};Reps[0]=10;Reps[1]=1:15;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=20;Qty[1].Line=1;MoreSets[0].Line=0;MoreSets[0].Reps=8;MoreSets[0].Unit=kg;MoreSets[0].Value=40;MoreSets[1].Line=1;MoreSets[1].Reps=1:15");
        await Edit(page);
        await page.Locator("[data-open-part]").ClickAsync();
        await page.Locator("[data-open-line]").First.ClickAsync();
        await AssertStep(page, "Bench press");
        await Assertions.Expect(page.Locator(".set-edit")).ToHaveCountAsync(2);
        await phone.AssertNoHorizontalScroll();

        // The set touched last is the one copied; a set added copies the one above it.
        await page.GetByLabel("Série 2 : charge").FillAsync("42,5");
        await page.GetByRole(AriaRole.Button, new() { Name = "Copier la série 2 sur toutes" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-spread]")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter une série" }).ClickAsync();
        await page.GetByLabel("Série 3 : reps").FillAsync("6");
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-rows] .mv-sum")).ToHaveTextAsync(["8 · 8 · 6 reps · 42,5 kg", "3 × 1:15"]);
        await Continue(page, "OK");
        await Save(page);

        var part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal(
            ["Bench press 8 42.5", "Bench press 8 42.5", "Bench press 6 42.5", "Rest 75 ", "Rest 75 ", "Rest 75 "],
            part.Movements.OrderBy(m => m.Position).ThenBy(m => m.SetPosition).Select(m => FormattableString.Invariant($"{m.Movement!.Name} {m.Reps ?? m.RestSeconds} {m.Quantities.SingleOrDefault()?.Value:0.##}")));
    }

    private static Task Edit(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Modifier", Exact = true }).ClickAsync();

    private static async Task Save(IPage page)
    {
        await page.Locator("[data-save-session]:visible").ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
    }

    // #797: what an attempt changes is said by the script before it is saved, in the words of the page of the session.
    [Fact]
    public async Task A_benchmark_opens_on_its_score_and_says_what_was_changed_before_it_is_saved()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/benchmarks/fran");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Homme" }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();

        await AssertStep(page, "Date et score");
        await Assertions.Expect(page.Locator("[data-step=end] .eyebrow")).ToHaveTextAsync("Benchmark · Fran · Rx");
        await phone.AssertNoHorizontalScroll();
        await page.Locator("[data-wod] a.stretched").ClickAsync();
        await page.Locator("[data-rows] [data-open-line]").First.ClickAsync();
        await page.GetByLabel("Série 1 : charge").FillAsync("35");
        await page.GetByLabel("Série 2 : charge").FillAsync("35");
        await page.GetByLabel("Série 3 : charge").FillAsync("35");
        await Continue(page, "OK");
        await Continue(page, "OK");
        await page.Locator("#st-p1-time").FillAsync("4:48");
        await Continue(page);
        await page.Locator("#rpe-8").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-cards] [data-changes]")).ToContainTextAsync("La charge du Thruster.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await page.WaitForURLAsync(Script.SessionPage);
        await Assertions.Expect(page.Locator("main .tag-modified").First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("4:48");
    }

    // #796: the pages of a correction on a copy, whose score is asked on the way; without a network the entry waits, and is
    // corrected on the copy of the page, which has no session of its own.
    [Fact]
    public async Task A_session_is_done_again_already_filled_and_waits_without_a_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await SaveAmrap(page);
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await page.GetByRole(AriaRole.Link, new() { Name = "Refaire un autre jour" }).ClickAsync();

        await AssertStep(page, "Ta séance");
        await Assertions.Expect(page.Locator("[data-said]")).ToContainTextAsync("sans son score ni son RPE");
        await Assertions.Expect(page.Locator("[data-cards] .tile-name")).ToHaveTextAsync(["Wall ball", "Burpee"]);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" })).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
        await page.Locator("[data-cards] a.stretched").ClickAsync();
        await page.Locator("[data-rows] [data-open-line]").First.ClickAsync();
        await page.Locator("#st-n").FillAsync("20");
        await Continue(page, "OK");
        await Continue(page, "OK");
        await page.Locator("[data-to-score]").ClickAsync();
        await page.Locator("#st-p1-rounds").FillAsync("6");
        await Continue(page);
        await page.Locator("#rpe-8").CheckAsync();
        await Continue(page);
        await AssertStep(page, "Ta séance");

        await phone.CutNetwork();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await page.Locator("[data-outbox-pending=session] li a").First.ClickAsync();
        await AssertStep(page, "Ta séance");
        await page.Locator("#notes").FillAsync("Au parc");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await phone.RestoreNetwork();

        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(2, new() { Timeout = 30_000 });
        await using var scope = phone.App.Services.CreateAsyncScope();
        var sessions = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().Include(s => s.Parts).ThenInclude(p => p.Movements).ToListAsync(TestContext.Current.CancellationToken);
        var again = Assert.Single(sessions, s => s.Notes == "Au parc");
        var amrap = Assert.IsType<AmrapPart>(Assert.Single(again.Parts));
        Assert.Equal("6 8 20", FormattableString.Invariant($"{amrap.Rounds} {again.Rpe} {amrap.Movements.Single(m => m.Position == 0).Reps}"));
        Assert.Equal(15, (int?)Assert.IsType<AmrapPart>(Assert.Single(sessions, s => s.Id != again.Id).Parts.Single()).Movements.Single(m => m.Position == 0).Reps);
    }

    /// <summary>AMRAP 12: 15 wall balls at 9 kg and 10 burpees, 5 rounds and 4 reps, posted as the steps do.</summary>
    private static async Task SaveAmrap(IPage page)
    {
        await page.Visit(Address);
        async Task<string?> Id(string name) => await page.Locator($"[data-group] [data-name='{name}']").First.GetAttributeAsync("data-id");
        await SavePart(page, $"Type=amrap;DurationMin=12;Movements[0]={await Id("Wall ball")};Movements[1]={await Id("Burpee")};Reps[0]=15;Reps[1]=10;Qty[0].Line=0;Qty[0].Unit=kg;Qty[0].Value=9;Qty[1].Line=1;Rounds=5;LastRoundState=partial;LastRound[0]=4");
    }

    /// <summary>Saves a session of one part, its fields posted as the pages do, and opens it.</summary>
    private static async Task SavePart(IPage page, string fields)
    {
        await page.Visit(Address);
        var saved = await page.EvaluateAsync<string>(
            """
            async (fields) => {
              const body = new URLSearchParams({
                __RequestVerificationToken: document.querySelector('input[name=__RequestVerificationToken]').value,
                Date: document.getElementById('date').value,
              });
              for (const field of fields.split(';')) body.append(`Parts[0].${field.slice(0, field.indexOf('='))}`, field.slice(field.indexOf('=') + 1));
              return (await fetch('/sessions/new', { method: 'POST', body })).url;
            }
            """,
            fields);
        await page.Visit(saved);
        Assert.Matches(Script.SessionPage, page.Url);
    }

    private static async Task<string> Words(Phone phone)
    {
        var session = await SavedSession(phone);
        var parts = session.Parts.OrderBy(p => p.Position).Select(p => p switch
        {
            RestPart rest => $"rest {rest.RestSeconds}",
            AmrapPart amrap => $"AMRAP {amrap.DurationSeconds}: {string.Join(", ", amrap.Movements.OrderBy(m => m.Position).Select(m => $"{m.Movement!.Name} {m.Reps}"))} = {amrap.Rounds} + {amrap.ExtraReps}",
            _ => p.GetType().Name,
        });
        return $"{string.Join(" | ", parts)} | {session.Rpe} {session.Notes}";
    }
}
