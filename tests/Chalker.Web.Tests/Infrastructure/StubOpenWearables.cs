using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// Stands for Open Wearables 0.11.0 (ADR 0058), as its source answers the calls Chalker makes (the contract is in a
/// comment of #832). It keeps every request, refuses one without the key, and can be told to fail.
/// </summary>
public sealed class StubOpenWearables : HttpMessageHandler
{
    public const string Key = "stub-wearables-key-0123456789";
    public const string BaseUrl = "http://open-wearables.test:8000";
    public const string Consent = "https://account.withings.com/oauth2_user/authorize2?client_id=x&state=";

    private readonly ConcurrentQueue<Sent> _requests = new();
    private int _states;

    public sealed record Sent(HttpMethod Method, string PathAndQuery, string? Body, string? Key);

    public IReadOnlyCollection<Sent> Requests => _requests;

    /// <summary>The users created, in order.</summary>
    public ConcurrentQueue<Guid> Users { get; } = new();

    /// <summary>The Withings connection of each user: status and last sync; absent means none.</summary>
    public ConcurrentDictionary<Guid, (string Status, DateTimeOffset? LastSyncedAt)> Connections { get; } = new();

    /// <summary>Every state given, the last one last.</summary>
    public ConcurrentQueue<string> States { get; } = new();

    /// <summary>Answers instead of the normal one, by the start of the path ("/api/v1/oauth/withings/callback", "DELETE /api/v1/users/"...).</summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> Faults { get; } = new();

    /// <summary>The address the callback redirects to on success; null redirects to the redirect_uri given at authorize.</summary>
    public string? RedirectUri { get; private set; }

    public void Clear() => _requests.Clear();

    public static HttpResponseMessage Throw() => throw new HttpRequestException("Connection refused");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var key = request.Headers.TryGetValues("X-Open-Wearables-API-Key", out var keys) ? keys.Single() : null;
        var path = request.RequestUri!.AbsolutePath;
        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        _requests.Enqueue(new(request.Method, request.RequestUri.PathAndQuery, body, key));

        foreach (var (prefix, fault) in Faults)
        {
            if ((request.Method + " " + path).StartsWith(prefix, StringComparison.Ordinal) || path.StartsWith(prefix, StringComparison.Ordinal))
            {
                return fault();
            }
        }

        if (path == "/api/v1/oauth/withings/callback")
        {
            // No key is needed here: Withings calls it. A refusal or a state it does not know gives the error page or a 400.
            var known = States.Contains(query["state"] ?? "");
            return known && query["code"] is { Length: > 0 }
                ? Redirect(RedirectUri!)
                : Json(HttpStatusCode.BadRequest, new { detail = "Invalid or expired state" });
        }

        if (key != Key)
        {
            return Json(HttpStatusCode.Unauthorized, new { detail = "Invalid API key" });
        }

        if (request.Method == HttpMethod.Post && path == "/api/v1/users")
        {
            var id = Guid.NewGuid();
            Users.Enqueue(id);
            return Json(HttpStatusCode.Created, new { id, first_name = (string?)null, email = (string?)null });
        }

        if (request.Method == HttpMethod.Get && path == "/api/v1/oauth/withings/authorize")
        {
            var state = $"stub-state-{Interlocked.Increment(ref _states)}-{Guid.NewGuid():N}";
            States.Enqueue(state);
            RedirectUri = query["redirect_uri"];
            return Json(HttpStatusCode.OK, new { authorization_url = Consent + state, state });
        }

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["api", "v1", "users", var user, "connections"] && request.Method == HttpMethod.Get)
        {
            var id = Guid.Parse(user);
            return Json(HttpStatusCode.OK, Connections.TryGetValue(id, out var c)
                ? new object[] { new { id = Guid.NewGuid(), user_id = id, provider = "withings", status = c.Status, last_synced_at = c.LastSyncedAt } }
                : []);
        }

        if (parts is ["api", "v1", "users", var owner, "connections", "withings", "data"] && request.Method == HttpMethod.Delete)
        {
            var id = Guid.Parse(owner);
            if (!Connections.TryGetValue(id, out var c))
            {
                return Json(HttpStatusCode.NotFound, new { detail = "Not found" });
            }

            Connections[id] = ("revoked", c.LastSyncedAt);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (parts is ["api", "v1", "users", var deleted] && request.Method == HttpMethod.Delete)
        {
            Connections.TryRemove(Guid.Parse(deleted), out _);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return Json(HttpStatusCode.NotFound, new { detail = "Not Found" });
    }

    /// <summary>The callback of Open Wearables after it has saved the tokens.</summary>
    public static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.SeeOther);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    public static HttpResponseMessage Json(HttpStatusCode status, object value) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
}
