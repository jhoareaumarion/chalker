using System.Text.Encodings.Web;

namespace Chalker.Web.Operations;

/// <summary>
/// What the browser shows between the brand and the app (ADR 0069): it opens the app at once, with a button in case the
/// browser wants a tap. Fixed French texts, no script, and no referrer: the address of this page holds the code.
/// </summary>
/// <param name="link">The address of the app; null when there is nothing to bring it.</param>
internal sealed class RelayReturnPage(int status, string title, string text, string? link, string button) : IResult
{
    public Task ExecuteAsync(HttpContext httpContext)
    {
        var target = Encode(link ?? "");
        var refresh = link is null ? "" : $"""<meta http-equiv="refresh" content="0;url={target}">""";
        var open = link is null ? "" : $"""<a class="btn btn-primary btn-block" href="{target}">{Encode(button)}</a>""";

        var response = httpContext.Response;
        response.StatusCode = status;
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.ContentType = "text/html; charset=utf-8";
        return response.WriteAsync($"""
            <!DOCTYPE html>
            <html lang="fr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
            {refresh}
            <title>{Encode(title)}</title>
            <link rel="icon" href="/assets/favicon.svg" type="image/svg+xml">
            <link rel="stylesheet" href="/css/tokens.css">
            <link rel="stylesheet" href="/css/chalker.css">
            </head>
            <body>
            <main class="page page-plain">
            <div class="stack-lg">
            <h1>{Encode(title)}</h1>
            <p>{Encode(text)}</p>
            {open}
            </div>
            </main>
            </body>
            </html>
            """, httpContext.RequestAborted);
    }

    private static string Encode(string value) => HtmlEncoder.Default.Encode(value);
}
