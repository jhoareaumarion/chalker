using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #195: a change that cannot reach the server is kept and applied exactly once. The rep-max form is the one that goes
// through the outbox so far.
public sealed class OutboxTests(PostgresServer postgres)
{
    private const string Kept = """
        () => new Promise((resolve) => {
          const open = indexedDB.open('chalker', 1);
          open.onupgradeneeded = () => open.result.createObjectStore('outbox', { keyPath: 'id', autoIncrement: true });
          open.onsuccess = () => {
            const all = open.result.transaction('outbox').objectStore('outbox').getAll();
            all.onsuccess = () => { open.result.close(); resolve(all.result.map((item) => item.state + ' ' + item.fields.find(([name]) => name === 'Load')[1] + (item.messages ? ' ' + item.messages.join(' ') : ''))); };
          };
        })
        """;

    [Fact]
    public async Task A_record_entered_without_a_network_is_kept_and_sent_once_it_returns()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();

        await Record(page, "100");
        await Assertions.Expect(page.GetByText("Gardé sur ce téléphone.")).ToBeVisibleAsync();
        await Record(page, "102,5");
        await Until(page, ["waiting 100", "waiting 102,5"]);

        // Closing the app and opening it again keeps them; it is then that they are sent.
        await page.ReloadAsync();
        await Until(page, ["waiting 100", "waiting 102,5"]);
        await phone.RestoreNetwork();
        // The page that said it needed the network is replaced by the form by itself.
        await Assertions.Expect(page.Locator("#load")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await page.GotoAsync("/prs");

        await Until(page, []);
        Assert.Equal(["100", "102.5"], await Records(phone));
    }

    [Fact]
    public async Task A_record_whose_answer_was_lost_is_not_created_twice()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");

        phone.App.LosingAnswers = true;
        phone.ExpectErrors = true;
        await Record(page, "100");
        await Until(page, ["waiting 100"]);
        phone.App.LosingAnswers = false;
        phone.ExpectErrors = false;
        await page.GotoAsync("/prs");

        await Until(page, []);
        Assert.Equal(["100"], await Records(phone));
    }

    [Fact]
    public async Task An_expired_sign_in_keeps_the_changes_and_asks_to_sign_in()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.Context.ClearCookiesAsync();
        phone.ExpectErrors = true;

        await Record(page, "100");

        await Assertions.Expect(page.GetByText("Reconnecte-toi", new() { Exact = true })).ToBeVisibleAsync();
        await Until(page, ["waiting 100"]);
        await phone.SignInAgain(StubUser.Member());
        phone.ExpectErrors = false;
        await page.GotoAsync("/prs");
        await Until(page, []);
        Assert.Equal(["100"], await Records(phone));
    }

    [Fact]
    public async Task Another_athlete_signing_in_does_not_send_them()
    {
        await using var phone = await Phone.Open(postgres, StubUser.Member("athlete-a"));
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();
        await Record(page, "100");
        await Until(page, ["waiting 100"]);
        await phone.RestoreNetwork();
        phone.ExpectErrors = true;
        await phone.Context.ClearCookiesAsync();

        await phone.SignInAgain(StubUser.Member("athlete-b"));
        phone.ExpectErrors = false;
        await page.GotoAsync("/prs");

        await Until(page, ["waiting 100"]);
        Assert.Empty(await Records(phone));
    }

    [Fact]
    public async Task A_refused_change_stays_with_the_message_and_does_not_block_the_next()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();
        await Record(page, "900");
        await Record(page, "100");
        await Until(page, ["waiting 900", "waiting 100"]);

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();
        await page.GotoAsync("/prs");

        await page.EvaluateAsync("() => new Promise((done) => setTimeout(done, 3000))");
        var left = Assert.Single(await page.EvaluateAsync<string[]>(Kept));
        Assert.StartsWith("refused 900 ", left, StringComparison.Ordinal);
        Assert.Contains("500", left, StringComparison.Ordinal);
        Assert.Equal(["100"], await Records(phone));
    }

    [Fact]
    public async Task Signing_out_with_changes_not_sent_warns_first_and_erases_them()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();
        await Record(page, "100");
        await Until(page, ["waiting 100"]);
        // The server stays out of reach for posts to the records, so that the change is still there.
        await phone.Context.RouteAsync("**/prs/new**", route => route.AbortAsync());
        phone.ExpectErrors = true;
        await phone.RestoreNetwork();
        await page.GotoAsync("/profile");

        await page.Locator("main form[data-signout] button[type=submit]").First.ClickAsync();
        var warning = page.Locator("main [data-signout-unsent]");
        await Assertions.Expect(warning).ToBeVisibleAsync();
        await warning.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(warning).ToBeHiddenAsync();
        await Until(page, ["waiting 100"]);

        await phone.Context.RouteAsync($"{phone.App.Url}signout", async route =>
        {
            var answer = await route.FetchAsync(new() { MaxRedirects = 0 });
            var headers = new Dictionary<string, string>(answer.Headers) { ["location"] = "/offline" };
            await route.FulfillAsync(new() { Response = answer, Headers = headers });
        });
        await page.Locator("main form[data-signout] button[type=submit]").First.ClickAsync();
        await warning.GetByRole(AriaRole.Button, new() { Name = "Effacer et me déconnecter" }).ClickAsync();
        await page.WaitForURLAsync("**/offline");

        Assert.Empty(await page.EvaluateAsync<string[]>(Kept));
    }

    [Fact]
    public async Task The_unsent_changes_are_counted_listed_and_discarded_after_confirmation()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.GotoAsync("/");
        await phone.WaitForTheCopies();
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();
        await Record(page, "100");
        await Assertions.Expect(page.Locator("[data-net='off']")).ToContainTextAsync("1 saisie à envoyer");
        await Record(page, "90");
        await Assertions.Expect(page.Locator("[data-net='off']")).ToContainTextAsync("2 saisies à envoyer");

        await page.Locator("[data-net='off'] a").ClickAsync();

        var cards = page.Locator("[data-outbox-list] > li");
        await Assertions.Expect(cards.First).ToContainTextAsync("Nouveau max");
        await Assertions.Expect(cards.First).ToContainTextAsync("1RM · 100 kg");
        await Assertions.Expect(cards.First).ToContainTextAsync("En attente");
        await phone.AssertNoHorizontalScroll();
        await cards.First.GetByRole(AriaRole.Button, new() { Name = "Supprimer", Exact = true }).ClickAsync();
        await cards.First.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(2);
        await cards.First.GetByRole(AriaRole.Button, new() { Name = "Supprimer", Exact = true }).ClickAsync();
        await cards.First.GetByRole(AriaRole.Button, new() { Name = "Oui, supprimer" }).ClickAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(1);
        await Until(page, ["waiting 90"]);
    }

    [Fact]
    public async Task A_refused_change_is_corrected_from_the_list_and_sent()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        await phone.CutNetwork();
        await Record(page, "900");
        phone.ExpectErrors = true;
        await phone.RestoreNetwork();
        await page.GotoAsync("/outbox");

        var card = page.Locator("[data-outbox-list] > li");
        await Assertions.Expect(card).ToContainTextAsync("Refusée par le serveur");
        await Assertions.Expect(card).ToContainTextAsync("500");
        await Assertions.Expect(page.Locator("[data-outbox-bar]")).ToContainTextAsync("1 saisie à corriger");
        await card.GetByRole(AriaRole.Link, new() { Name = "Corriger" }).ClickAsync();
        await Assertions.Expect(page.Locator("#load")).ToHaveValueAsync("900");
        await page.Locator("#load").FillAsync("90");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();

        await page.WaitForURLAsync("**/lifts/**");
        await Until(page, []);
        Assert.Equal(["90"], await Records(phone));
    }

    [Fact]
    public async Task A_server_that_stops_answering_is_treated_as_offline_and_what_waited_is_then_sent()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/prs/new");
        phone.App.Unreachable = true;
        phone.ExpectErrors = true;

        await Record(page, "100");

        await Assertions.Expect(page.Locator("[data-net='off']")).ToContainTextAsync("1 saisie à envoyer");
        phone.App.Unreachable = false;
        await Assertions.Expect(page.GetByText("Tout est envoyé")).ToBeVisibleAsync(new() { Timeout = 40_000 });
        await Until(page, []);
        Assert.Equal(["100"], await Records(phone));
    }

    private static async Task Record(IPage page, string load)
    {
        await page.Locator("#load").FillAsync(load);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await Assertions.Expect(page.Locator("#load")).ToHaveValueAsync("");
    }

    private static async Task Until(IPage page, string[] expected)
    {
        var kept = Array.Empty<string>();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            kept = await page.EvaluateAsync<string[]>(Kept);
            if (kept.SequenceEqual(expected))
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Equal(expected, kept);
    }

    /// <summary>The loads of every record on the server, lightest first.</summary>
    private static async Task<string[]> Records(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var loads = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters()
            .OrderBy(r => r.LoadKg).Select(r => r.LoadKg).ToListAsync();
        return [.. loads.Select(load => load.ToString("0.##", CultureInfo.InvariantCulture))];
    }
}
