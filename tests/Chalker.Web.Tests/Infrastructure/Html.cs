using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace Chalker.Web.Tests.Infrastructure;

public static class Html
{
    /// <summary>
    /// The page of a response. For the address of a session's card (/sessions#session-id, with or without ?shown=), where a saved session is
    /// shown, only that card is kept in <c>main</c>, as the part of the list the reader is taken to.
    /// </summary>
    public static async Task<IHtmlDocument> ReadHtml(this HttpResponseMessage response)
    {
        var page = new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        if (response.RequestMessage?.RequestUri is { } address && CardOf(address) is { } card
            && page.QuerySelector("main") is { } main && page.GetElementById(card) is { } shown)
        {
            main.InnerHtml = shown.OuterHtml;
        }

        return page;
    }

    private static string? CardOf(Uri address) =>
        address.Fragment.StartsWith("#session-", StringComparison.Ordinal) ? address.Fragment[1..] : null;

    /// <summary>The id of the session at the address of its card in the list, or of its page.</summary>
    public static string SessionId(string card) =>
        card.Contains("#session-", StringComparison.Ordinal) ? card[(card.IndexOf("#session-", StringComparison.Ordinal) + "#session-".Length)..] : card[(card.LastIndexOf('/') + 1)..];

    /// <summary>The long form of a saved session; without the query, the steps open when they can show it (ADR 0054).</summary>
    public static string EditPath(string card) => $"/sessions/{SessionId(card)}/edit?form=full";

    public static string DeletePath(string card) => $"/sessions/{SessionId(card)}/delete";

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
