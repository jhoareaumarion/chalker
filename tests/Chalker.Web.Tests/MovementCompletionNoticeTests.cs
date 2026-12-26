using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #430: the author of a movement the seed completed is told, once, by push and on the home page.
public sealed partial class NotificationTests
{
    [Fact]
    public async Task The_author_is_notified_once_without_the_name_and_nobody_else()
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        await Subscribe(author, Phone);
        var other = await _app.SignedInBrowser(StubUser.Member("other", "Otto Other"));
        await Subscribe(other, Phone + "-other");
        await AddedBy("author", "Sandbag carry", completed: true);
        await AddedBy("author", "Yoke carry", completed: false);

        await Notices();
        await Notices();

        var request = Assert.Single(_push.Requests);
        Assert.Equal(Phone, request.Uri);
        var notification = JsonElement.Parse(Decrypt(request.Body));
        Assert.Equal("Mouvement complété", notification.GetProperty("title").GetString());
        Assert.DoesNotContain("Sandbag", notification.GetProperty("body").GetString(), StringComparison.Ordinal);
        Assert.Equal("/", notification.GetProperty("url").GetString());
    }

    [Fact]
    public async Task The_home_page_tells_the_author_until_dismissed()
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var other = await _app.SignedInBrowser(StubUser.Member("other", "Otto Other"));
        await AddedBy("author", "Sandbag carry", completed: true);
        await AddedBy("author", "Yoke carry", completed: false);

        var home = await (await author.Get("/")).ReadHtml();
        Assert.Equal("Ton mouvement « Sandbag carry » est maintenant complet : il compte dans tes cartes musculaires.", home.QuerySelector(".alert:not([hidden]) p")!.TextContent);
        Assert.Null((await (await other.Get("/")).ReadHtml()).QuerySelector(".alert:not([hidden])"));

        var ids = home.QuerySelectorAll("input[name=ids]").Select(i => ("ids", i.GetAttribute("value")!)).ToArray();
        var refused = await other.Post("/?handler=Seen", await other.AntiforgeryToken("/"), ids);
        Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
        Assert.NotNull((await (await author.Get("/")).ReadHtml()).QuerySelector(".alert:not([hidden])"));

        var seen = await author.Post("/?handler=Seen", await author.AntiforgeryToken("/"), ids);
        Assert.Equal(HttpStatusCode.Redirect, seen.StatusCode);
        Assert.Null((await (await author.Get("/")).ReadHtml()).QuerySelector(".alert:not([hidden])"));
    }

    [Fact]
    public async Task Several_movements_are_told_in_one_message()
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        await AddedBy("author", "Yoke carry", completed: true);
        await AddedBy("author", "Sandbag carry", completed: true);

        var home = await (await author.Get("/")).ReadHtml();

        var alert = Assert.Single(home.QuerySelectorAll(".alert:not([hidden])"));
        Assert.Equal("Tes mouvements « Sandbag carry », « Yoke carry » sont maintenant complets : ils comptent dans tes cartes musculaires.", alert.QuerySelector("p")!.TextContent);
    }

    // #1139: nothing is sent once the site is read only; what was not sent is, should the switch be undone.
    [Theory]
    [InlineData("switched_at = now()", "switched_at = null")]
    [InlineData("read_only_from = '2020-01-01'", "read_only_from = null")]
    public async Task Nothing_is_told_while_the_site_is_read_only(string closed, string open)
    {
        var author = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        await Subscribe(author, Phone);
        await AddedBy("author", "Yoke carry", completed: true);
        await Athletes(closed);

        await Notices();
        Assert.Empty(_push.Requests);

        await Athletes(open);
        await Notices();
        Assert.Single(_push.Requests);
    }

    /// <summary>A movement the athlete added, completed as <c>migrate</c> does once the seed holds it (#429).</summary>
    private async Task AddedBy(string subject, string name, bool completed)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var author = await db.Athletes.Where(a => a.Subject == subject).Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
        var movement = Movement.AddedBy(author, name, isLift: false, _app.Time.GetUtcNow());
        if (completed)
        {
            movement.Complete(_app.Time.GetUtcNow());
        }

        db.Movements.Add(movement);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task Notices() => _app.Services.GetRequiredService<MovementCompletionNotices>().SendDue(TestContext.Current.CancellationToken);
}
