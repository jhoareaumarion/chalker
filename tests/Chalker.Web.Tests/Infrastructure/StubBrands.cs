using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// Stands for the token addresses of Polar and Withings (ADR 0069), with the answers of their public documentation and
/// values that are easy to find in a log. It keeps every request.
/// </summary>
public sealed class StubBrands : HttpMessageHandler
{
    public const string PolarId = "made-up-polar-id";
    public const string PolarSecret = "made-up-polar-secret-4d1f";
    public const string WithingsId = "made-up-withings-id";
    public const string WithingsSecret = "made-up-withings-secret-9b27";
    public const string AccessToken = "made-up-access-token-77aa";
    public const string NextRenewalToken = "made-up-next-renewal-token-55cc";
    public const string UserId = "90817263544536271";

    public const string PolarTokens = $$"""{"access_token":"{{AccessToken}}","token_type":"bearer","expires_in":31535999,"x_user_id":{{UserId}}}""";
    public const string WithingsTokens = $$$"""{"status":0,"body":{"userid":"{{{UserId}}}","access_token":"{{{AccessToken}}}","refresh_token":"{{{NextRenewalToken}}}","scope":"user.metrics","expires_in":10800,"token_type":"Bearer"}}""";

    private readonly ConcurrentQueue<Sent> _requests = new();

    public sealed record Sent(HttpMethod Method, string Url, string? Authorization, string Body);

    public IReadOnlyCollection<Sent> Requests => _requests;

    /// <summary>The answer to every request; null gives the tokens of the brand asked.</summary>
    public Func<CancellationToken, Task<HttpResponseMessage>>? Answer { get; set; }

    public void Answers(string body, HttpStatusCode status = HttpStatusCode.OK) => Answer = _ => Task.FromResult(Json(status, body));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _requests.Enqueue(new(request.Method, request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
        return Answer is { } answer
            ? await answer(cancellationToken)
            : Json(HttpStatusCode.OK, request.RequestUri.Host == "polarremote.com" ? PolarTokens : WithingsTokens);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
