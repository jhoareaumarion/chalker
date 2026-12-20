using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static Chalker.E2E.Tests.StepsTests;

namespace Chalker.E2E.Tests;

// #704, ADR 0052: the form of a new session follows its date, what is hidden is neither sent nor lost, and the photo
// rows of « Quel WOD ? » are the script's.
public sealed class NewSessionTests(PostgresServer postgres)
{
    private const string WithScore = "Le score et le RPE déjà saisis ne seront pas enregistrés avec la séance planifiée. Remets une date passée pour les retrouver.";

    [Fact]
    public async Task The_form_follows_its_date_and_a_refused_plan_gives_back_the_score_it_did_not_send()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        var notice = page.Locator("[data-unsaved-result]");
        await page.GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await Assertions.Expect(page.Locator("#p1-rounds")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#p1-later-amrap")).ToBeHiddenAsync();

        // Nothing typed: nothing to say.
        await page.Locator("#date").FillAsync(InDays(phone, 1));
        await AssertToCome(page);
        await Assertions.Expect(page.Locator("#p1-later-amrap")).ToBeVisibleAsync();
        await Assertions.Expect(notice).ToBeHiddenAsync();

        await page.Locator("#date").FillAsync(InDays(phone, -1));
        await AssertPast(page);
        await page.Locator("#p1-rounds").FillAsync("6");
        await page.Locator("#rpe-7").CheckAsync();
        await page.Locator("#date").FillAsync(InDays(phone, 1));
        await AssertToCome(page);
        await Assertions.Expect(notice).ToHaveTextAsync(WithScore);
        await phone.AssertNoHorizontalScroll();

        // Refused for its missing duration and WOD: the server never saw the score, which is still there.
        string? sent = null;
        page.Request += (_, request) => sent = request.Method == "POST" ? request.PostData : sent;
        // The browser reports the refusal (422) in the console.
        phone.ExpectErrors = true;
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await Assertions.Expect(page.Locator(".error-summary")).ToBeVisibleAsync();
        phone.ExpectErrors = false;
        Assert.DoesNotContain(".Rounds=", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("Rpe", sent, StringComparison.Ordinal);
        await AssertToCome(page);
        await Assertions.Expect(notice).ToHaveTextAsync(WithScore);
        await page.Locator("#date").FillAsync(InDays(phone, -1));
        await AssertPast(page);
        await Assertions.Expect(page.Locator("#p1-rounds")).ToHaveValueAsync("6");
        await Assertions.Expect(page.Locator("#rpe-7")).ToBeCheckedAsync();

        await page.Locator("#p1-dur-min").FillAsync("14");
        await page.Locator("#p1-desc").FillAsync("Cindy");
        await page.Locator("#date").FillAsync(InDays(phone, 1));
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        using var scope = phone.App.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal((true, (short?)null), (saved.IsPlanned, saved.Rpe));
    }

    [Fact]
    public async Task A_hidden_score_survives_a_round_trip_that_redraws_the_form_and_the_app_being_closed()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Script.OpenPicker(page);
        await page.Locator("#p1-dur-min").FillAsync("10");
        await Script.Tick(page, "Burpee");
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        await page.Locator("#p1-rounds").FillAsync("3");
        await page.Locator("#date").FillAsync(InDays(phone, 1));

        await page.Locator("#p1-mv .line-menu summary").ClickAsync();
        await Script.Swap(page, () => page.Locator("#p1-mv button[value^='mv-edit']").ClickAsync());
        await AssertToCome(page);
        await Assertions.Expect(page.Locator("[data-unsaved-result]")).ToHaveTextAsync(WithScore);

        await page.Visit("/sessions");
        await page.Visit("/sessions/new");
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await AssertToCome(page);
        await page.Locator("#date").FillAsync(InDays(phone, -1));
        await Assertions.Expect(page.Locator("#p1-rounds")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#p1-rounds")).ToHaveValueAsync("3");
    }

    [Fact]
    public async Task To_come_is_judged_with_the_clock_of_the_server_in_the_athletes_zone_whatever_the_phone_says()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        // The clock of the phone is two days late.
        await page.Clock.SetFixedTimeAsync(phone.App.Time.GetUtcNow().AddDays(-2).UtcDateTime);
        await page.Visit("/sessions/new");

        await AssertPast(page);
        await page.Locator("#date").FillAsync(InDays(phone, -1));
        await AssertPast(page);
        await page.Locator("#date").FillAsync(At(phone, TimeSpan.FromMinutes(1)));
        await AssertToCome(page);
    }

    [Fact]
    public async Task Renfo_libre_opens_without_a_network_with_a_Renfo_and_is_planned_by_its_date()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit("/");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Renfo libre" }).ClickAsync();

        // The copy of the page is the one of « WOD libre »: the address says that it opens on a Renfo (#795).
        await AssertStep(page, "Que fais-tu\u202f?");
        await Assertions.Expect(page.Locator("[data-step=round] .eyebrow")).ToHaveTextAsync("Nouvelle séance · Renfo libre");
        await Assertions.Expect(page.Locator("[data-step=round] [data-back]")).ToHaveAttributeAsync("href", "/sessions/choose");
        await page.Locator("[data-add-move]:visible").ClickAsync();
        await page.Locator("[data-group] [data-name='Bench press']").ClickAsync();
        await page.GetByLabel("Série 1 : charge").FillAsync("40");
        await page.GetByRole(AriaRole.Button, new() { Name = "Copier la série 1 sur toutes" }).ClickAsync();
        await Continue(page, "OK");
        await page.Locator("[data-group] [data-rest]").ClickAsync();
        await Continue(page);
        await Continue(page);
        await Assertions.Expect(page.Locator("[data-step=round] .mv-sum")).ToHaveTextAsync(["3 × 10 reps · 40 kg", "3 × 1:00"]);
        await phone.AssertNoHorizontalScroll();
        await Continue(page);
        await page.Locator("#date").FillAsync(InDays(phone, 2));
        await Continue(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();

        await page.WaitForURLAsync("**/sessions");
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("Renfo");
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold.planned")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        var part = Assert.IsType<AccessoryPart>(Assert.Single((await SavedSession(phone)).Parts));
        Assert.Equal(["Bench press 10 40", "Bench press 10 40", "Bench press 10 40", "Rest 60 ", "Rest 60 ", "Rest 60 "], part.Movements.OrderBy(m => m.Position).ThenBy(m => m.SetPosition).Select(m => FormattableString.Invariant($"{m.Movement!.Name} {m.Reps ?? m.RestSeconds} {m.Quantities.SingleOrDefault()?.Value:0.##}")));
    }

    [Fact]
    public async Task The_photo_rows_need_the_script_and_the_network()
    {
        await using var phone = await Phone.Open(postgres, configure: app =>
        {
            app.Settings["Chalker:PhotoReading:BaseUrl"] = "https://llm.test";
            app.Settings["Chalker:PhotoReading:ApiKey"] = "test-key";
        });
        var page = phone.Page;
        await page.Visit("/sessions/choose/wod");
        var rows = page.Locator("[data-photo-rows]");
        await Assertions.Expect(rows.Locator(".row-title")).ToHaveTextAsync(["Prendre le tableau en photo", "Choisir une photo"]);
        await Assertions.Expect(rows).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        var plain = await phone.PageWithoutScript();
        await plain.Visit("/sessions/choose/wod");
        await Assertions.Expect(plain.Locator("a.pick")).ToHaveCountAsync(2);
        await Assertions.Expect(plain.Locator("[data-photo-rows]")).ToBeHiddenAsync();

        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit("/sessions/choose/wod");
        await Assertions.Expect(rows.Locator("label.row[aria-disabled=true]")).ToHaveCountAsync(2);
        await Assertions.Expect(rows.Locator("[data-hint]")).ToHaveTextAsync(["Indisponible hors connexion", "Indisponible hors connexion"]);
        await Assertions.Expect(rows.Locator("input[type=file]:disabled")).ToHaveCountAsync(2);
        await phone.RestoreNetwork();
    }

    private static string InDays(Phone phone, int days) => At(phone, TimeSpan.FromDays(days));

    private static string At(Phone phone, TimeSpan fromNow) =>
        TimeZoneInfo.ConvertTime(phone.App.Time.GetUtcNow() + fromNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static async Task AssertToCome(IPage page)
    {
        await Assertions.Expect(page.Locator(".actionbar button[type=submit]")).ToHaveAccessibleNameAsync("Planifier");
        await Assertions.Expect(page.Locator("fieldset.rpe")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#p1-rounds")).ToBeHiddenAsync();
    }

    private static async Task AssertPast(IPage page)
    {
        await Assertions.Expect(page.Locator(".actionbar button[type=submit]")).ToHaveAccessibleNameAsync("Enregistrer la séance");
        await Assertions.Expect(page.Locator("fieldset.rpe")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-unsaved-result]")).ToBeHiddenAsync();
    }
}
