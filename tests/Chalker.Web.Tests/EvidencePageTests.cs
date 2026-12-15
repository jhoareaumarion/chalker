using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #209: what the suggestions and the muscle map rest on.
public class EvidencePageTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_page_lists_every_supporting_movement_of_every_skill_with_a_french_level_and_grade()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var catalogue = _app.Services.GetRequiredService<SkillCatalogue>();

        var page = await Get(browser, "/skills/evidence");

        var shown = page.QuerySelectorAll("details.ev-sk").ToDictionary(d => d.QuerySelector("summary")!.TextContent);
        foreach (var skill in catalogue.All.Where(s => s.SupportedBy.Count > 0))
        {
            var rows = shown[skill.Name].QuerySelectorAll("li").Select(li => li.FirstChild!.TextContent);
            Assert.Equal(skill.SupportedBy.Concat(skill.Fallbacks).Select(l => l.Movement), rows);
        }

        // A missing resource key would show as the key itself.
        Assert.DoesNotContain("Evidence.", page.Body!.TextContent, StringComparison.Ordinal);
        Assert.Equal(5, page.QuerySelectorAll(".ev-grades dt").Length);
        Assert.Contains("Repli sans matériel", page.Body.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_skills_page_and_the_muscle_review_link_to_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        foreach (var path in new[] { "/skills", "/muscles" })
        {
            var page = await Get(browser, path);
            Assert.NotNull(page.QuerySelector("a[href='/skills/evidence']"));
        }
    }

    private static async Task<IHtmlDocument> Get(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }
}
