using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace Chalker.Web.Tests.Infrastructure;

public static class Html
{
    public static async Task<IHtmlDocument> ReadHtml(this HttpResponseMessage response) =>
        new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static Task<HttpResponseMessage> Get(this HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
}

public static class Forms
{
    /// <summary>The type checked on each part of the session form, in order; null for a part with none (#78).</summary>
    public static IEnumerable<string?> PartTypes(this AngleSharp.Dom.IParentNode page) =>
        page.QuerySelectorAll("section.part").Select(part => part.QuerySelector(".seg-types input[checked]")?.GetAttribute("value"));

    /// <summary>The antiforgery token of the first form on <paramref name="path"/>.</summary>
    public static async Task<string> AntiforgeryToken(this HttpClient browser, string path = "/")
    {
        var response = await browser.Get(path);
        var page = await response.ReadHtml();
        return page.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value")
            ?? throw new InvalidOperationException($"No form on {path}: {(int)response.StatusCode} {response.Headers.Location} {page.Title}");
    }

    public static Task<HttpResponseMessage> Post(this HttpClient browser, string path, string? antiforgeryToken, params (string Name, string Value)[] fields)
    {
        var values = fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)).ToList();
        if (antiforgeryToken is not null)
        {
            values.Add(new("__RequestVerificationToken", antiforgeryToken));
        }

        return browser.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(values), TestContext.Current.CancellationToken);
    }
}
