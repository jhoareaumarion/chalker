using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

public class HealthTests(PostgresServer postgres)
{
    [Fact]
    public async Task Healthz_on_the_management_port_answers_200_without_details()
    {
        await using var app = new ChalkerFactory(postgres);
        await app.InitializeAsync();

        var response = await app.CreateManagementClient().GetAsync(new Uri("/healthz", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Readyz_answers_200_when_the_database_is_migrated()
    {
        await using var app = new ChalkerFactory(postgres);
        await app.InitializeAsync();

        var response = await app.CreateManagementClient().GetAsync(new Uri("/readyz", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Readyz_answers_503_when_a_migration_is_pending()
    {
        await using var app = new ChalkerFactory(postgres) { Migrate = false };
        await app.InitializeAsync();

        var response = await app.CreateManagementClient().GetAsync(new Uri("/readyz", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Readyz_answers_503_when_the_database_is_unreachable()
    {
        await using var app = new ChalkerFactory(postgres) { Migrate = false };
        app.Settings["Chalker:Database:Port"] = "1";
        await app.InitializeAsync();

        var response = await app.CreateManagementClient().GetAsync(new Uri("/readyz", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/readyz")]
    public async Task Health_endpoints_are_not_served_on_the_application_port(string path)
    {
        await using var app = new ChalkerFactory(postgres);
        await app.InitializeAsync();

        var response = await app.CreateBrowser().GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("ready", body, StringComparison.Ordinal);
    }
}
