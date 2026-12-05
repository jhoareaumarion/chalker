using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #23: my Chalker account exists automatically after my first sign-in.
public class AthleteTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_first_sign_in_creates_an_athlete_identified_by_issuer_and_subject()
    {
        await _app.SignedInBrowser(StubUser.Member("sub-1"));

        var athlete = Assert.Single(await Athletes());
        Assert.Equal(StubIdentityProvider.Issuer, athlete.Issuer);
        Assert.Equal("sub-1", athlete.Subject);
        Assert.Equal("Enzo Muzart", athlete.DisplayName);
    }

    [Fact]
    public async Task Signing_in_again_after_a_change_in_Keycloak_gives_the_same_athlete_with_the_new_name()
    {
        await _app.SignedInBrowser(new StubUser("sub-1", "Enzo Muzart", "enzo", "chalker"));
        var first = Assert.Single(await Athletes());

        await _app.SignedInBrowser(new StubUser("sub-1", "Enzo M.", "enzo.m", "chalker"));

        var again = Assert.Single(await Athletes());
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(first.JoinedAt, again.JoinedAt);
        Assert.Equal("Enzo M.", again.DisplayName);
    }

    [Fact]
    public async Task A_username_is_never_used_to_match_an_account()
    {
        await _app.SignedInBrowser(new StubUser("sub-1", "Enzo", "same-username", "chalker"));

        await _app.SignedInBrowser(new StubUser("sub-2", "Someone else", "same-username", "chalker"));

        Assert.Equal(2, (await Athletes()).Count);
    }

    [Fact]
    public async Task The_profile_shows_my_display_name_and_the_date_I_joined_in_French()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var joined = TimeZoneInfo.ConvertTime(Assert.Single(await Athletes()).JoinedAt, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));

        var response = await browser.Get("/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var values = (await response.ReadHtml()).QuerySelectorAll(".dl dd").Select(d => d.TextContent).ToList();
        Assert.Equal("Enzo Muzart", values[0]);
        Assert.Equal(joined.ToString("d MMMM yyyy", new System.Globalization.CultureInfo("fr-FR")), values[1]);
        Assert.Matches(@"^\d{1,2} (janvier|février|mars|avril|mai|juin|juillet|août|septembre|octobre|novembre|décembre) \d{4}$", values[1]);
    }

    private async Task<List<Chalker.Domain.Athlete>> Athletes()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
    }
}
