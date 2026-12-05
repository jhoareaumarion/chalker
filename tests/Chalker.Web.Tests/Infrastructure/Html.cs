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
