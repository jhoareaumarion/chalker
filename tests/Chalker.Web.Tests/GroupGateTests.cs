using System.Net;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #19: only members of the Chalker group can use the app.
public class GroupGateTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_member_of_the_group_reaches_the_app()
    {
        var browser = await _app.SignedInBrowser(new StubUser("member", "Enzo", "enzo", "other", "chalker"));

        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/")).StatusCode);
    }

    public static TheoryData<string> NonMemberGroups() => ["", "other", "/chalker", "Chalker"];

    [Theory]
    [MemberData(nameof(NonMemberGroups))]
    public async Task A_user_outside_the_group_gets_the_French_403_page_and_no_account(string group)
    {
        var browser = await _app.SignedInBrowser(new StubUser("stranger", "Stranger", "stranger", group.Length == 0 ? [] : [group]));

        var redirect = await browser.Get("/");
        Assert.Equal(Authentication.AccessDeniedPath, redirect.Headers.Location!.OriginalString);
        var page = await browser.Get(Authentication.AccessDeniedPath);

        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        var html = await page.ReadHtml();
        Assert.Equal("Tu n'as pas accès à Chalker", html.QuerySelector("h1")!.TextContent);
        Assert.NotNull(html.QuerySelector("form[method=post][action='/signout'] button"));
        Assert.DoesNotContain("Stranger", html.Source.Text, StringComparison.Ordinal);
        Assert.Equal(0, await AthleteCount());

        // No page of the app is reachable either.
        Assert.Equal(Authentication.AccessDeniedPath, (await browser.Get("/profile")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Without_the_group_claim_access_is_denied()
    {
        var browser = await _app.SignedInBrowser(new StubUser("no-claim", "No Claim", "nc"));

        Assert.Equal(Authentication.AccessDeniedPath, (await browser.Get("/")).Headers.Location!.OriginalString);
        Assert.Equal(0, await AthleteCount());
    }

    [Fact]
    public async Task Removed_from_the_group_the_user_loses_access_when_the_session_ends()
    {
        await _app.SignedInBrowser(new StubUser("leaver", "Leaver", "leaver", "chalker"));
        _app.Time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1));

        // Next sign-in (forced by the 24-hour session) carries the groups as they are now.
        var browser = await _app.SignedInBrowser(new StubUser("leaver", "Leaver", "leaver"));

        Assert.Equal(Authentication.AccessDeniedPath, (await browser.Get("/")).Headers.Location!.OriginalString);
    }

    private async Task<int> AthleteCount()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.CountAsync(TestContext.Current.CancellationToken);
    }
}

public class ConfiguredGroupGateTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres)
    {
        Settings = { ["Chalker:Auth:GroupClaim"] = "roles", ["Chalker:Auth:RequiredGroup"] = "lifters" },
    };

    public ValueTask InitializeAsync()
    {
        _app.Idp.GroupClaim = "roles";
        return _app.InitializeAsync();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_claim_name_and_required_value_come_from_configuration()
    {
        var member = await _app.SignedInBrowser(new StubUser("m", "M", "m", "lifters"));
        var other = await _app.SignedInBrowser(new StubUser("o", "O", "o", "chalker"));

        Assert.Equal(HttpStatusCode.OK, (await member.Get("/")).StatusCode);
        Assert.Equal(Authentication.AccessDeniedPath, (await other.Get("/")).Headers.Location!.OriginalString);
    }
}
