using System.Buffers.Text;
using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #554: reset my account and start Chalker again from scratch.
public class ResetAccountTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Profile_ends_with_the_reset_block_and_its_dialog_with_the_athletes_own_counts()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Fill(browser, "Sandbag reset one");

        var page = await (await browser.Get("/profile")).ReadHtml();

        var section = page.QuerySelector("main section[aria-labelledby=h-reset]")!;
        Assert.Equal("Repartir de zéro", section.QuerySelector("h2")!.TextContent);
        var sections = page.QuerySelectorAll("main .stack-lg > section");
        Assert.Same(section, sections[^1]);
        var open = section.QuerySelector("a.btn.btn-danger[data-reset-open]")!;
        Assert.Equal("/profile/reset", open.GetAttribute("href"));
        Assert.Equal("Réinitialiser mon compte", open.TextContent.Trim());

        var dialog = page.QuerySelector("dialog[data-reset-dialog]")!;
        Assert.Equal("Réinitialiser ton compte ?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Equal(["1 séance", "1 record", "1 skill acquis", "Ta taille et tes poids", "Tes réglages : séance, standards, fuseau horaire", "Les sauvegardes chiffrées de ton appli Android, si tu en as"], Lines(dialog));
        var form = dialog.QuerySelector("form[method=post][action='/profile/reset']")!;
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal("Pour confirmer, tape EFFACER", form.QuerySelector("label[for=reset-word]")!.TextContent);
        Assert.True(form.QuerySelector("button[type=submit][data-reset-submit]")!.HasAttribute("disabled"));
        Assert.Equal("Annuler", form.QuerySelector("button[type=button][data-reset-cancel]")!.TextContent);
    }

    [Fact]
    public async Task A_count_at_zero_stays_in_the_list_and_more_than_one_takes_the_plural()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/profile");
        await Record(browser, token, "100");
        await Record(browser, token, "110");

        var page = await (await browser.Get("/profile/reset")).ReadHtml();

        Assert.Equal("Réinitialiser ton compte ?", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal(["0 séance", "2 records", "0 skill acquis", "Ta taille et tes poids", "Tes réglages : séance, standards, fuseau horaire", "Les sauvegardes chiffrées de ton appli Android, si tu en as"], Lines(page.QuerySelector("main")!));
        Assert.False(page.QuerySelector("main button[type=submit]")!.HasAttribute("disabled"));
        Assert.Equal("/profile", page.QuerySelector("main .actionbar a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_reset_deletes_everything_the_athlete_owns_and_signs_them_out_of_Chalker_and_Keycloak()
    {
        var athlete = await _app.SignedInBrowser(StubUser.Member("reset-a", "Athlete A"));
        await Fill(athlete, "Sandbag reset a");
        var other = await _app.SignedInBrowser(StubUser.Member("reset-b", "Athlete B"));
        await Fill(other, "Sandbag reset b");
        var (a, b) = (await AthleteId("reset-a"), await AthleteId("reset-b"));
        var before = await Owned(b);
        var movements = await MovementCount();

        // An athlete named in the request changes nothing: the athlete is the one of the session.
        var response = await athlete.Post("/profile/reset", await athlete.AntiforgeryToken("/profile"), ("Word", "EFFACER"), ("AthleteId", b.ToString()), ("athleteId", b.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), location.ToString(), StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(QueryHelpers.ParseQuery(location.Query)["id_token_hint"]));
        Assert.Equal("\"storage\"", Assert.Single(response.Headers.GetValues("Clear-Site-Data")));
        var cleared = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(Authentication.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("expires=Thu, 01 Jan 1970", cleared, StringComparison.OrdinalIgnoreCase);

        Assert.Null(await AthleteIdOrNull("reset-a"));
        Assert.Equal(new OwnedCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), await Owned(a));
        Assert.Equal(before, await Owned(b));
        Assert.True(before.Sessions > 0 && before.Records > 0 && before.Skills > 0 && before.Devices > 0 && before.Operations > 0 && before.Weights > 0 && before.SignIns > 0 && before.Dismissals > 0);

        // The shared catalogue keeps every movement, the one the athlete added included, without its author.
        Assert.Equal(movements, await MovementCount());
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Null(await db.Movements.Where(m => m.Name == "Sandbag reset a").Select(m => m.CreatedByAthleteId).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(b, await db.Movements.Where(m => m.Name == "Sandbag reset b").Select(m => m.CreatedByAthleteId).SingleAsync(TestContext.Current.CancellationToken));

        // Signed out: the next page asks for the login again.
        Assert.StartsWith(StubIdentityProvider.AuthorizationEndpoint.ToString(), (await athlete.Get("/profile")).Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await other.Get("/profile")).StatusCode);
    }

    [Fact]
    public async Task Keycloak_returns_to_the_public_page_that_says_the_reset_is_done()
    {
        var page = await (await _app.CreateBrowser().Get("/profile/reset/done")).ReadHtml();

        Assert.Equal("Ton compte a été réinitialisé.", page.QuerySelector("main [role=status]")!.TextContent);
        Assert.Equal("Tu repars de zéro", page.QuerySelector("main h1")!.TextContent);
        var again = page.QuerySelector("main a.btn-primary")!;
        Assert.Equal("Se reconnecter", again.TextContent);
        Assert.Equal("/", again.GetAttribute("href"));
        Assert.Null(page.QuerySelector("nav"));
    }

    [Theory]
    [InlineData("effacer")]
    [InlineData("  Effacer ")]
    public async Task The_word_is_accepted_in_any_case_with_spaces_around(string word)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", word));

        Assert.StartsWith(StubIdentityProvider.EndSessionEndpoint.ToString(), response.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Null(await AthleteIdOrNull("athlete-a"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("EFACER")]
    [InlineData("EFFACER MAINTENANT")]
    public async Task A_wrong_word_is_refused_on_the_field_and_deletes_nothing(string word)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Fill(browser, "Sandbag reset wrong");
        var id = await AthleteId("athlete-a");
        var before = await Owned(id);

        var response = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", word));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Tape EFFACER pour confirmer.", page.QuerySelector("#reset-word-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("#reset-word")!.GetAttribute("aria-invalid"));
        Assert.Equal(before, await Owned(id));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/profile")).StatusCode);
    }

    [Fact]
    public async Task Without_an_antiforgery_token_the_reset_is_refused_with_403()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/profile/reset", antiforgeryToken: null, ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotNull(await AthleteIdOrNull("athlete-a"));
    }

    [Fact]
    public async Task Signing_in_again_after_the_reset_is_a_first_arrival_with_every_page_empty()
    {
        var user = StubUser.Member("reset-again", "Athlete Again");
        var browser = await _app.SignedInBrowser(user);
        await Fill(browser, "Sandbag reset again");
        var old = await AthleteId("reset-again");
        await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile"), ("Word", "EFFACER"));

        var callback = await _app.SignIn(browser, user);

        Assert.Equal(Authentication.FirstArrivalPath, callback.Headers.Location!.OriginalString);
        var fresh = await AthleteId("reset-again");
        Assert.NotEqual(old, fresh);
        Assert.Equal(new OwnedCounts(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0), await Owned(fresh));
        var profile = await (await browser.Get("/profile")).ReadHtml();
        Assert.Equal(["0 séance", "0 record", "0 skill acquis", "Ta taille et tes poids", "Tes réglages : séance, standards, fuseau horaire", "Les sauvegardes chiffrées de ton appli Android, si tu en as"], Lines(profile.QuerySelector("dialog")!));
    }

    /// <summary>A done session with a movement the athlete adds, a record sent by the outbox, an achieved skill and a device.</summary>
    private async Task Fill(HttpClient browser, string newMovement)
    {
        var token = await browser.AntiforgeryToken("/profile");
        var session = await browser.Post("/sessions/new", token, ("Date", "2026-12-01"), ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", "new:" + newMovement));
        Assert.Equal(HttpStatusCode.Redirect, session.StatusCode);
        await Record(browser, token, "100", operation: true);
        var goal = _app.Services.GetRequiredService<SkillCatalogue>().Get("ring-row").Levels.Count.ToString(CultureInfo.InvariantCulture);
        var skill = await browser.Post("/skills/ring-row", token, ("Position", goal), ("Date", "2026-06-27"), ("Note", ""), ("Confirmed", "false"));
        Assert.Equal(HttpStatusCode.Redirect, skill.StatusCode);
        var weight = await browser.Post("/profile/weight/new", token, ("Weight", "74,5"), ("Date", "2026-06-27"));
        Assert.Equal(HttpStatusCode.Redirect, weight.StatusCode);

        var athlete = Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete")));
        await using var scope = _app.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        await using var db = new ChalkerDbContext(options, CurrentAthlete.For(athlete));
        db.PrAttemptDismissals.Add(new PrAttemptDismissal(await LiftId("back squat"), 1, 110, DateTimeOffset.UtcNow));
        db.PushSubscriptions.Add(DeviceSubscription.Create(
            $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid()}", Base64Url.EncodeToString(new byte[65]), Base64Url.EncodeToString(new byte[16]), DateTimeOffset.UtcNow)!);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task Record(HttpClient browser, string token, string load, bool operation = false)
    {
        var lift = await LiftId("back squat");
        (string, string)[] fields = [("Lift", lift.ToString()), ("Reps", "1"), ("Load", load), ("Date", "2026-11-01"), ("Note", "")];
        var response = await browser.Post("/prs/new", token, operation ? [.. fields, ("Operation", Guid.NewGuid().ToString())] : fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static List<string> Lines(AngleSharp.Dom.IElement scope) =>
        [.. scope.QuerySelectorAll("#reset-what li").Select(li => li.TextContent.Trim())];

    private sealed record OwnedCounts(int Athletes, int Sessions, int Parts, int Lines, int Quantities, int Sets, int Records, int Skills, int Devices, int Operations, int Weights, int SignIns, int Dismissals);

    /// <summary>Every row of the athlete, which only a test reads across athletes: the application's filter hides them without one.</summary>
    private async Task<OwnedCounts> Owned(Guid athlete)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var cancel = TestContext.Current.CancellationToken;
        return new(
            await db.Athletes.CountAsync(a => a.Id == athlete, cancel),
            await db.Sessions.IgnoreQueryFilters().CountAsync(s => s.AthleteId == athlete, cancel),
            await db.SessionParts.IgnoreQueryFilters().CountAsync(p => p.AthleteId == athlete, cancel),
            await db.PartMovements.IgnoreQueryFilters().CountAsync(m => m.AthleteId == athlete, cancel),
            await db.LineQuantities.IgnoreQueryFilters().CountAsync(q => q.AthleteId == athlete, cancel),
            await db.StrengthSets.IgnoreQueryFilters().CountAsync(s => s.AthleteId == athlete, cancel) + await db.PlannedSets.IgnoreQueryFilters().CountAsync(s => s.AthleteId == athlete, cancel),
            await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(r => r.AthleteId == athlete, cancel),
            await db.SkillAchievements.IgnoreQueryFilters().CountAsync(s => s.AthleteId == athlete, cancel),
            await db.PushSubscriptions.IgnoreQueryFilters().CountAsync(s => s.AthleteId == athlete, cancel),
            await db.AppliedOperations.IgnoreQueryFilters().CountAsync(o => o.AthleteId == athlete, cancel),
            await db.BodyWeights.IgnoreQueryFilters().CountAsync(w => w.AthleteId == athlete, cancel),
            await db.AuthSessions.CountAsync(s => s.AthleteId == athlete, cancel),
            await db.PrAttemptDismissals.IgnoreQueryFilters().CountAsync(d => d.AthleteId == athlete, cancel));
    }

    private async Task<int> MovementCount()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Guid> AthleteId(string subject) => await AthleteIdOrNull(subject) ?? throw new InvalidOperationException("No athlete " + subject);

    private async Task<Guid?> AthleteIdOrNull(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes
            .Where(a => a.Subject == subject).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
