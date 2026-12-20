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
        await AssertStep(page, "Date, scores et RPE");
        await page.Locator("#st-p2-rounds").FillAsync("6");
        await page.Locator("#rpe-8").CheckAsync();
        await phone.AssertNoHorizontalScroll();
        await Continue(page, "OK");
        await Assertions.Expect(page.Locator("[data-band-scores]")).ToContainTextAsync("RPE 8");
        await page.Locator("#notes").FillAsync("Relu");
        await Save(page);

        Assert.Equal("rest 120 | AMRAP 720: Wall ball 20, Pull-up 10 = 6 + 4 | 8 Relu", await Words(phone));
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
        await page.Locator("#st-duration").EvaluateAsync("field => { field.value = '500'; field.form.dispatchEvent(new Event('input')); field.closest('section').querySelector('[data-next]').click(); }");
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
        await AssertStep(page, "Date, scores et RPE");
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

    private static Task Edit(IPage page) => page.GetByRole(AriaRole.Link, new() { Name = "Modifier", Exact = true }).ClickAsync();

    private static async Task Save(IPage page)
    {
        await page.Locator("[data-save-session]:visible").ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
    }

    /// <summary>AMRAP 12: 15 wall balls at 9 kg and 10 burpees, 5 rounds and 4 reps, posted as the steps do.</summary>
    private static async Task SaveAmrap(IPage page)
    {
        await page.Visit(Address);
        var saved = await page.EvaluateAsync<string>(
            """
            async () => {
              const id = (name) => document.querySelector(`[data-group] [data-name="${name}"]`).dataset.id;
              const body = new URLSearchParams({
                __RequestVerificationToken: document.querySelector('input[name=__RequestVerificationToken]').value,
                Date: document.getElementById('date').value, 'Parts[0].Type': 'amrap', 'Parts[0].DurationMin': '12',
                'Parts[0].Movements[0]': id('Wall ball'), 'Parts[0].Movements[1]': id('Burpee'), 'Parts[0].Reps[0]': '15', 'Parts[0].Reps[1]': '10',
                'Parts[0].Qty[0].Line': '0', 'Parts[0].Qty[0].Unit': 'kg', 'Parts[0].Qty[0].Value': '9', 'Parts[0].Qty[1].Line': '1',
                'Parts[0].Rounds': '5', 'Parts[0].LastRoundState': 'partial', 'Parts[0].LastRound[0]': '4',
              });
              return (await fetch('/sessions/new', { method: 'POST', body })).url;
            }
            """);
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
