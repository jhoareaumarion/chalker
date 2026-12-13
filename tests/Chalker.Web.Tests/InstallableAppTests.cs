using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// A browser offers to install Chalker only with a manifest and PNG icons of the sizes it declares.
public class InstallableAppTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_manifest_and_its_icons_are_served_without_signing_in()
    {
        var page = await (await (await _app.SignedInBrowser(StubUser.Member())).Get("/")).ReadHtml();
        var link = Assert.Single(page.QuerySelectorAll("link[rel=manifest]")).GetAttribute("href")!;

        var response = await _app.CreateBrowser().Get(link);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/manifest+json", response.Content.Headers.ContentType?.MediaType);

        using var manifest = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("standalone", manifest.RootElement.GetProperty("display").GetString());

        var sizes = new List<int>();
        foreach (var icon in manifest.RootElement.GetProperty("icons").EnumerateArray())
        {
            var file = await _app.CreateBrowser().Get(icon.GetProperty("src").GetString()!);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("image/png", file.Content.Headers.ContentType?.MediaType);

            // The PNG header holds the width and height at bytes 16 and 20.
            var png = await file.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
            var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
            var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
            Assert.Equal(icon.GetProperty("sizes").GetString(), $"{width}x{height}");
            sizes.Add(width);
        }

        Assert.Contains(192, sizes);
        Assert.Contains(512, sizes);
    }
}
